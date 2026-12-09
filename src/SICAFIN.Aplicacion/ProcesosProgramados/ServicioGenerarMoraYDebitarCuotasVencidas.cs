using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Credito;


namespace SICAFIN.Aplicacion.ProcesosProgramados;

/// <summary>Comando para generar mora y debitar cuotas vencidas autorizadas (<c>CU-D15.3</c>, <c>SCRUM-75</c>).</summary>
public sealed record GenerarMoraYDebitarCuotasComando(
    Guid ComandoId,
    DateOnly FechaCorte,
    IReadOnlySet<Guid>? CreditosConDebitoAutorizado = null);

/// <summary>Resultado consolidado de la generación de mora y débito automático (<c>CU-D15.3</c>, <c>SCRUM-75</c>).</summary>
public sealed record GenerarMoraYDebitarCuotasDto(
    DateOnly FechaCorte,
    int CuotasVencidasProcesadas,
    long MoraGeneradaDeltaCentavos,
    int CuotasDebitadas,
    long TotalDebitadoCentavos,
    int DebitosOmitidosPorSaldoInsuficiente);

/// <summary>
/// Caso de uso <c>CU-D15.3 Generar mora y debitar cuotas vencidas</c> (<c>SCRUM-75</c>, <c>DEC-50</c>, JPRF Art. 37):
/// liquida interés de mora multiplicativo solo sobre el capital vencido (sin anatocismo), pasa el crédito a
/// <c>NO_DEVENGA</c> mientras existan cuotas vencidas y, cuando el socio autorizó el débito y su saldo disponible
/// cubre lo vencido (<c>R-02</c>), debita ahorro y aplica pago con contabilización atómica (<c>SD-C1</c>).
/// </summary>
public sealed class ServicioGenerarMoraYDebitarCuotasVencidas(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    ICuentaAhorroRepositorio cuentasAhorro,
    IProcesosFinancierosRepositorio financieros,
    Contabilizar contabilizar)
{
    public const string PermisoGenerarMora = "d15.generar_mora_y_debitar_cuotas_vencidas";
    private const string CodigoTipoDebitoCuota = "TRANSF_AHO";
    private const string Operacion = "D15.GenerarMoraYDebitarCuotasVencidas";
    private const string TablaEntidad = "cre_cargo_credito";

    /// <summary>Procesa cuotas vencidas, genera interés de mora y ejecuta débitos automáticos autorizados.</summary>
    public Task<RespuestaAplicacion<GenerarMoraYDebitarCuotasDto>> ProcesarVencidas(
        GenerarMoraYDebitarCuotasComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<GenerarMoraYDebitarCuotasDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para generar mora y debitar cuotas vencidas."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<GenerarMoraYDebitarCuotasDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        if (comando.FechaCorte == default)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<GenerarMoraYDebitarCuotasDto>(
                "E-CRE-MORA-FECHA",
                "La fecha de corte es obligatoria para generar mora."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaGenerarMora(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<GenerarMoraYDebitarCuotasDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        GenerarMoraYDebitarCuotasComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var ryp = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!ryp.Permisos.Contains(PermisoGenerarMora, StringComparer.Ordinal))
            {
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", $"El usuario no cuenta con el permiso {PermisoGenerarMora}.");
            }
        }

        var baseRes = await parametros.BaseDiasAnio(comando.FechaCorte, ct).ConfigureAwait(false);
        if (baseRes.EsFallo || baseRes.Valor is not { } baseDias || baseDias <= 0)
        {
            return Error.Funcional("E-REG-PARAMETRO-NO-VIGENTE", "No existe BASE_DIAS_ANIO vigente para el cálculo de mora.");
        }

        var recargosRes = await CargarRecargosMoraAsync(comando.FechaCorte, ct).ConfigureAwait(false);
        if (recargosRes.EsFallo)
        {
            return recargosRes.Error;
        }

        var cuotas = await financieros.ListarCuotasVencidasParaMora(tx, comando.FechaCorte, ct).ConfigureAwait(false);
        var creditosAfectados = new HashSet<Guid>();
        var cuotasProcesadas = 0;
        long deltaMoraTotal = 0;
        var cuotasDebitadas = 0;
        long totalDebitado = 0;
        var omitidosSaldo = 0;
        Guid? primerId = null;

        Guid? tipoPagoId = null;
        Guid? canalDebitoId = null;

        foreach (var cuota in cuotas)
        {
            var diasRetraso = comando.FechaCorte.DayNumber - cuota.Vencimiento.DayNumber;
            if (diasRetraso <= 0)
            {
                continue;
            }

            var capitalVencido = cuota.CapitalCentavos - cuota.CapitalPagadoCentavos;
            var calc = MotorMora.CalcularMoraAcumulada(
                Dinero.DeCentavos(capitalVencido),
                Tasa.DeMillonesimas(cuota.TasaNominalAnualMillonesimas),
                diasRetraso,
                baseDias,
                recargosRes.Valor);
            if (calc.EsFallo)
            {
                return calc.Error;
            }

            var moraAcumulada = Math.Max(cuota.MoraYaRegistradaCentavos, calc.Valor.MoraAcumulada.Centavos);
            var deltaMora = Math.Max(0L, moraAcumulada - cuota.MoraYaRegistradaCentavos);

            if (!string.Equals(cuota.EstadoCuota, "VENCIDA", StringComparison.Ordinal) || deltaMora > 0)
            {
                await financieros.MarcarCuotaVencidaYRegistrarMora(
                    tx,
                    cuota.CuotaId,
                    cuota.CargoMoraExistenteId,
                    capitalVencido,
                    moraAcumulada,
                    ct).ConfigureAwait(false);
            }

            creditosAfectados.Add(cuota.CreditoId);
            cuotasProcesadas++;
            deltaMoraTotal += deltaMora;
            primerId ??= cuota.CuotaId;

            if (comando.CreditosConDebitoAutorizado is not null
                && comando.CreditosConDebitoAutorizado.Contains(cuota.CreditoId))
            {
                var moraPendiente = Math.Max(0L, moraAcumulada - cuota.MoraPagadaCentavos - cuota.MoraCondonadaCentavos);
                var interesPendiente = Math.Max(0L, cuota.InteresCentavos - cuota.InteresPagadoCentavos);
                var montoVencidoCuota = moraPendiente + interesPendiente + capitalVencido;

                if (montoVencidoCuota <= 0)
                {
                    continue;
                }

                var cuentaDebito = await financieros.ObtenerCuentaAhorroParaDebito(tx, cuota.SocioId, ct).ConfigureAwait(false);
                if (cuentaDebito is null)
                {
                    omitidosSaldo++;
                    continue;
                }

                // R-02 + CA-7: débito solo sobre el disponible real respetando saldo bloqueado y saldo mínimo del componente.
                var disponibleCuenta = cuentaDebito.SaldoContableCentavos - cuentaDebito.SaldoBloqueadoCentavos - cuentaDebito.SaldoMinimoCentavos;
                var disponibleComponente = cuentaDebito.SaldoComponenteCentavos - cuentaDebito.SaldoMinimoCentavos;
                var disponible = Math.Min(disponibleCuenta, disponibleComponente);
                if (disponible < montoVencidoCuota)
                {
                    omitidosSaldo++;
                    continue;
                }

                tipoPagoId ??= await cuentasAhorro.ObtenerTipoTransaccionPorCodigo(tx, CodigoTipoDebitoCuota, ct).ConfigureAwait(false);
                canalDebitoId ??= await financieros.ObtenerCanalDebitoCuentaId(tx, ct).ConfigureAwait(false);
                if (tipoPagoId is null || canalDebitoId is null)
                {
                    return Error.Tecnico("E-CRE-DEBITO-CONFIG", "Falta configurar el tipo de transacción de pago o el canal DEBITO_CUENTA.");
                }

                var partidas = new List<PartidaAContabilizar>(3);
                var referenciaCuota = $"DEBITO-CUOTA-{cuota.Numero}";
                if (moraPendiente > 0)
                {
                    partidas.Add(new PartidaAContabilizar(
                        Dinero.DeCentavos(moraPendiente),
                        Componente: "MORA",
                        ProductoId: cuota.ProductoId,
                        SegmentoId: cuota.SegmentoId,
                        EstadoCartera: cuota.EstadoCartera,
                        SocioId: cuota.SocioId,
                        Referencia: referenciaCuota));
                }

                if (interesPendiente > 0)
                {
                    partidas.Add(new PartidaAContabilizar(
                        Dinero.DeCentavos(interesPendiente),
                        Componente: "INTERES",
                        ProductoId: cuota.ProductoId,
                        SegmentoId: cuota.SegmentoId,
                        EstadoCartera: cuota.EstadoCartera,
                        SocioId: cuota.SocioId,
                        Referencia: referenciaCuota));
                }

                if (capitalVencido > 0)
                {
                    partidas.Add(new PartidaAContabilizar(
                        Dinero.DeCentavos(capitalVencido),
                        Componente: "CAPITAL",
                        ProductoId: cuota.ProductoId,
                        SegmentoId: cuota.SegmentoId,
                        EstadoCartera: cuota.EstadoCartera,
                        SocioId: cuota.SocioId,
                        Referencia: referenciaCuota));
                }

                var contabRes = await contabilizar.EjecutarEnTransaccion(
                    tx,
                    new SolicitudContabilizacion(
                        tipoPagoId.Value,
                        Dinero.DeCentavos(montoVencidoCuota),
                        $"Débito automático cuota #{cuota.Numero}",
                        SocioId: cuota.SocioId,
                        FechaContable: comando.FechaCorte,
                        AprobadoPor: null,
                        Partidas: partidas,
                        PermitirSesionSistema: sesion.EsSistema),
                    ct).ConfigureAwait(false);
                if (contabRes.EsFallo)
                {
                    return contabRes.Error;
                }

                await financieros.RegistrarDebitoAutomaticoCuota(
                    tx,
                    cuota.CreditoId,
                    cuota.CuotaId,
                    cuota.CargoMoraExistenteId,
                    cuentaDebito.CuentaAhorroId,
                    cuentaDebito.ComponenteId,
                    contabRes.Valor.TransaccionId,
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    canalDebitoId.Value,
                    comando.FechaCorte,
                    montoVencidoCuota,
                    moraPendiente,
                    interesPendiente,
                    capitalVencido,
                    cuentaDebito.SaldoComponenteCentavos - montoVencidoCuota,
                    cuentaDebito.UltimaSecuenciaMovimiento + 1,
                    cuotaQuedaPagada: true,
                    ct).ConfigureAwait(false);

                cuotasDebitadas++;
                totalDebitado += montoVencidoCuota;
            }
        }

        foreach (var creditoId in creditosAfectados)
        {
            await financieros.ActualizarEstadoMoraCredito(tx, creditoId, comando.FechaCorte, ct).ConfigureAwait(false);
        }

        var dto = new GenerarMoraYDebitarCuotasDto(
            comando.FechaCorte,
            cuotasProcesadas,
            deltaMoraTotal,
            cuotasDebitadas,
            totalDebitado,
            omitidosSaldo);

        return new SalidaComando<GenerarMoraYDebitarCuotasDto>((primerId ?? comando.ComandoId).ToString("D"), dto);
    }

    private async Task<Resultado<RecargosMoraVigentes>> CargarRecargosMoraAsync(DateOnly fecha, CancellationToken ct)
    {
        var r1 = await parametros.ObtenerVigente("RECARGO_MORA_1_15", fecha, ct).ConfigureAwait(false);
        var r2 = await parametros.ObtenerVigente("RECARGO_MORA_16_30", fecha, ct).ConfigureAwait(false);
        var r3 = await parametros.ObtenerVigente("RECARGO_MORA_31_60", fecha, ct).ConfigureAwait(false);
        var r4 = await parametros.ObtenerVigente("RECARGO_MORA_MAS_60", fecha, ct).ConfigureAwait(false);
        if (r1 is null || r2 is null || r3 is null || r4 is null)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "Faltan parámetros vigentes RECARGO_MORA_* en reg_parametro_normativo.");
        }

        return new RecargosMoraVigentes(r1.Valor, r2.Valor, r3.Valor, r4.Valor);
    }

    private sealed class EstrategiaGenerarMora(
        ServicioGenerarMoraYDebitarCuotasVencidas dueno,
        GenerarMoraYDebitarCuotasComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<GenerarMoraYDebitarCuotasDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioGenerarMoraYDebitarCuotasVencidas.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<GenerarMoraYDebitarCuotasDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueno.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
