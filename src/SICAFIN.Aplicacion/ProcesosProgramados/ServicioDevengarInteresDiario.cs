using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Aplicacion.ProcesosProgramados;

/// <summary>Comando para devengar interés diario de ahorro.</summary>
public sealed record DevengarInteresDiarioComando(
    Guid ComandoId,
    DateOnly Fecha);

/// <summary>Resultado consolidado del devengamiento diario.</summary>
public sealed record DevengarInteresDiarioDto(
    DateOnly Fecha,
    int BaseDiasAnio,
    int CuentasEvaluadas,
    int DevengosRegistrados,
    int DevengosOmitidosYaExistentes,
    long TotalInteresMillonesimasCentavo);

/// <summary>
/// Caso de uso Devengar interés diario (JPRF L. I Cap. X Art. 45):
/// calcula el interés diario en millonésimas de centavo usando <c>BASE_DIAS_ANIO</c> vigente en
/// <c>reg_parametro_normativo</c>, evita sesgo de redondeo diario y es idempotente por día.
/// </summary>
public sealed class ServicioDevengarInteresDiario(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    IProcesosFinancierosRepositorio financieros,
    IAsientoContableRepositorio? asientos = null)
{
    public const string PermisoDevengarInteres = "d15.devengar_interes_diario";
    private const string Operacion = "D15.DevengarInteresDiario";
    private const string TablaEntidad = "aho_interes_ahorro_diario";

    /// <summary>Ejecuta el devengamiento diario de intereses para todas las cuentas activas.</summary>
    public Task<RespuestaAplicacion<DevengarInteresDiarioDto>> DevengarDia(
        DevengarInteresDiarioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<DevengarInteresDiarioDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para devengar interés diario."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<DevengarInteresDiarioDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        if (comando.Fecha == default)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<DevengarInteresDiarioDto>(
                "E-AHO-DEVENGO-FECHA",
                "La fecha del devengamiento diario es obligatoria."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaDevengar(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<DevengarInteresDiarioDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        DevengarInteresDiarioComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var ryp = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!ryp.Permisos.Contains(PermisoDevengarInteres, StringComparer.Ordinal))
            {
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", $"El usuario no cuenta con el permiso {PermisoDevengarInteres}.");
            }
        }

        var baseRes = await parametros.BaseDiasAnio(comando.Fecha, ct).ConfigureAwait(false);
        if (baseRes.EsFallo)
        {
            return baseRes.Error;
        }

        if (baseRes.Valor is not { } baseDias || baseDias <= 0)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "No existe un parámetro BASE_DIAS_ANIO vigente y positivo para la fecha indicada.");
        }

        var cuentas = await financieros.ListarCuentasActivasConTasaVigente(tx, comando.Fecha, ct).ConfigureAwait(false);
        var registrados = 0;
        var omitidos = 0;
        long totalMillonesimas = 0;
        long totalDeltaCentavos = 0;
        Guid? primerId = null;

        foreach (var cuenta in cuentas)
        {
            if (await financieros.ExisteDevengoDiario(tx, cuenta.CuentaAhorroId, comando.Fecha, ct).ConfigureAwait(false))
            {
                omitidos++;
                continue;
            }

            if (cuenta.TasaNominalAnualMillonesimas <= 0)
            {
                continue;
            }

            var calc = MotorInteres.DevengarDia(
                Dinero.DeCentavos(cuenta.SaldoContableCentavos),
                Tasa.DeMillonesimas(cuenta.TasaNominalAnualMillonesimas),
                baseDias);
            if (calc.EsFallo)
            {
                return calc.Error;
            }

            var devengoId = Guid.CreateVersion7();
            primerId ??= devengoId;
            await financieros.InsertarDevengoDiario(
                tx,
                new DevengoDiarioEntrada(
                    devengoId,
                    cuenta.CuentaAhorroId,
                    comando.Fecha,
                    cuenta.SaldoContableCentavos,
                    cuenta.TasaNominalAnualMillonesimas,
                    baseDias,
                    calc.Valor.InteresMillonesimasCentavo),
                ct).ConfigureAwait(false);

            var totalMillonesimasCuenta = checked(cuenta.DevengosNoCapitalizadosMillonesimas + calc.Valor.InteresMillonesimasCentavo);
            var acumuladoRes = MotorInteres.CapitalizarMes([totalMillonesimasCuenta]);
            if (acumuladoRes.EsFallo)
            {
                return acumuladoRes.Error;
            }

            var nuevoAcumuladoCentavos = acumuladoRes.Valor.Centavos;
            await financieros.ActualizarInteresAcumuladoCuenta(
                tx,
                cuenta.CuentaAhorroId,
                nuevoAcumuladoCentavos,
                ct).ConfigureAwait(false);

            var deltaCuenta = nuevoAcumuladoCentavos - cuenta.InteresAcumuladoActualCentavos;
            if (deltaCuenta > 0)
            {
                totalDeltaCentavos += deltaCuenta;
            }

            registrados++;
            totalMillonesimas += calc.Valor.InteresMillonesimasCentavo;
        }

        if (totalDeltaCentavos > 0 && asientos is { } asientosRepo)
        {
            var contabRes = await ContabilizarDevengoDiarioAsync(tx, asientosRepo, comando.Fecha, totalDeltaCentavos, ct).ConfigureAwait(false);
            if (contabRes.EsFallo)
            {
                return contabRes.Error;
            }
        }

        var dto = new DevengarInteresDiarioDto(
            comando.Fecha,
            baseDias,
            cuentas.Count,
            registrados,
            omitidos,
            totalMillonesimas);
        return new SalidaComando<DevengarInteresDiarioDto>((primerId ?? comando.ComandoId).ToString("D"), dto);
    }

    private async Task<Resultado> ContabilizarDevengoDiarioAsync(
        ITransaccionUnidadDeTrabajo tx,
        IAsientoContableRepositorio asientosRepo,
        DateOnly fecha,
        long montoCentavos,
        CancellationToken ct)
    {
        var periodo = await asientosRepo.ObtenerPeriodoParaFecha(tx, fecha, ct).ConfigureAwait(false);
        if (periodo is null || !periodo.EstaAbierto)
        {
            return Error.Funcional(
                CodigosError.Con008,
                "No existe un periodo contable abierto para contabilizar el devengo diario de intereses.");
        }

        var (cuentaDebeId, cuentaHaberId) = await financieros.ObtenerCuentasContablesDevengoAhorro(tx, ct).ConfigureAwait(false);
        if (cuentaDebeId is not { } debeId || cuentaHaberId is not { } haberId)
        {
            return Error.Tecnico(
                "E-CON-CUENTA-NO-CONFIGURADA",
                "Faltan las cuentas contables 410115 o 250105 para contabilizar el devengo diario.");
        }

        var numeroAsiento = await asientosRepo.GenerarSiguienteNumeroAsiento(tx, fecha, ct).ConfigureAwait(false);
        var borradorRes = AsientoContable.CrearBorrador(
            numeroAsiento,
            periodo.PeriodoContableId,
            fecha,
            TipoAsiento.Provision,
            OrigenAsiento.Automatico,
            $"Devengo diario de intereses de ahorro {fecha:yyyy-MM-dd}",
            AsientoContable.UsuarioSistemaId);
        if (borradorRes.EsFallo)
        {
            return borradorRes.Error;
        }

        var asiento = borradorRes.Valor;
        var monto = Dinero.DeCentavos(montoCentavos);
        var refDevengo = $"DEVENGO-{fecha:yyyyMMdd}";
        var debeRes = asiento.Debitar(debeId, monto, null, refDevengo);
        if (debeRes.EsFallo)
        {
            return debeRes.Error;
        }

        var haberRes = asiento.Acreditar(haberId, monto, null, refDevengo);
        if (haberRes.EsFallo)
        {
            return haberRes.Error;
        }

        var ambitoSistema = sesion.EsSistema ? null : sesion.AmbitoSistema();
        try
        {
            await asientosRepo.InsertarBorradorYDetalles(tx, asiento, ct).ConfigureAwait(false);
            var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);
            if (aprobacion.EsFallo)
            {
                return aprobacion.Error;
            }

            await asientosRepo.Aprobar(tx, asiento.AsientoId, AsientoContable.UsuarioSistemaId, ct).ConfigureAwait(false);
        }
        finally
        {
            ambitoSistema?.Dispose();
        }

        return Resultado.Exito();
    }

    private sealed class EstrategiaDevengar(
        ServicioDevengarInteresDiario dueno,
        DevengarInteresDiarioComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<DevengarInteresDiarioDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioDevengarInteresDiario.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<DevengarInteresDiarioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueno.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
