using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Aplicacion.ProcesosProgramados;

/// <summary>Comando para capitalizar intereses de ahorro al cierre de mes.</summary>
public sealed record CapitalizarInteresesComando(
    Guid ComandoId,
    DateOnly FechaCierreMes);

/// <summary>Error aislado de una cuenta durante la capitalización.</summary>
public sealed record ErrorCapitalizacionCuentaDto(Guid CuentaAhorroId, string Codigo, string Mensaje);

/// <summary>Resultado consolidado de la capitalización mensual.</summary>
public sealed record CapitalizarInteresesDto(
    string Periodo,
    DateOnly FechaCierreMes,
    int CuentasCapitalizadas,
    int CuentasConError,
    long TotalInteresCapitalizadoCentavos,
    int AlertasResuGeneradas,
    IReadOnlyList<ErrorCapitalizacionCuentaDto> Errores);

/// <summary>
/// Caso de uso Capitalizar intereses:
/// suma los devengos diarios del mes, redondea al centavo, contabiliza atómicamente cada capitalización
/// (<c>tes_transaccion</c> + <c>con_asiento_contable</c>), aplica la excepción para tope RESU
/// (registra el interés debido y genera alerta) y aísla errores por cuenta.
/// </summary>
public sealed class ServicioCapitalizarIntereses(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    ICuentaAhorroRepositorio cuentasAhorro,
    IProcesosFinancierosRepositorio financieros,
    IAlertaLavadoRepositorio alertasLavado,
    Contabilizar contabilizar)
{
    public const string PermisoCapitalizarIntereses = "d15.capitalizar_intereses";
    private const string CodigoTipoCapitalizacion = "CAPITALIZACION";
    private const string Operacion = "D15.CapitalizarIntereses";
    private const string TablaEntidad = "aho_capitalizacion_ahorro";

    /// <summary>Ejecuta la capitalización mensual de intereses de ahorro.</summary>
    public Task<RespuestaAplicacion<CapitalizarInteresesDto>> CapitalizarMes(
        CapitalizarInteresesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CapitalizarInteresesDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para capitalizar intereses."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CapitalizarInteresesDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        if (comando.FechaCierreMes == default)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CapitalizarInteresesDto>(
                "E-AHO-CAPITALIZACION-FECHA",
                "La fecha de cierre de mes es obligatoria para capitalizar intereses."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaCapitalizar(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<CapitalizarInteresesDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        CapitalizarInteresesComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var ryp = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!ryp.Permisos.Contains(PermisoCapitalizarIntereses, StringComparer.Ordinal))
            {
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", $"El usuario no cuenta con el permiso {PermisoCapitalizarIntereses}.");
            }
        }

        var tipoId = await cuentasAhorro.ObtenerTipoTransaccionPorCodigo(tx, CodigoTipoCapitalizacion, ct).ConfigureAwait(false);
        if (tipoId is null)
        {
            return Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", "No existe el tipo de transacción CAPITALIZACION.");
        }

        var umbralResuRes = await parametros.UmbralResu(comando.FechaCierreMes, ct).ConfigureAwait(false);
        var umbralResu = umbralResuRes.EsExito ? umbralResuRes.Valor : null;
        var topeInclusivoRes = await parametros.TopeResuInclusivo(comando.FechaCierreMes, ct).ConfigureAwait(false);
        var topeInclusivo = topeInclusivoRes.EsExito && (topeInclusivoRes.Valor ?? true);

        var periodo = comando.FechaCierreMes.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var pendientes = await financieros.ListarCuentasConDevengosPendientes(tx, periodo, ct).ConfigureAwait(false);

        var capitalizadas = 0;
        long totalCentavos = 0;
        var alertasResu = 0;
        var errores = new List<ErrorCapitalizacionCuentaDto>();
        Guid? primerId = null;

        foreach (var cuenta in pendientes)
        {
            if (await financieros.ExisteCapitalizacionPeriodo(tx, cuenta.CuentaAhorroId, periodo, ct).ConfigureAwait(false))
            {
                continue;
            }

            var totalRes = MotorInteres.CapitalizarMes(cuenta.DevengosMillonesimasCentavo);
            if (totalRes.EsFallo)
            {
                errores.Add(new ErrorCapitalizacionCuentaDto(cuenta.CuentaAhorroId, totalRes.Error.Codigo, totalRes.Error.Mensaje));
                continue;
            }

            var interes = totalRes.Valor;
            if (interes.Centavos <= 0)
            {
                continue;
            }

            var cuentaDominio = await cuentasAhorro.ObtenerPorId(tx, cuenta.CuentaAhorroId, ct).ConfigureAwait(false);
            if (cuentaDominio is null)
            {
                errores.Add(new ErrorCapitalizacionCuentaDto(
                    cuenta.CuentaAhorroId,
                    "E-AHO-CUENTA-NO-ENCONTRADA",
                    "No se encontró la cuenta de ahorro para capitalizar intereses."));
                continue;
            }

            if (cuentaDominio.Estado == EstadoCuentaAhorro.Cancelada)
            {
                errores.Add(new ErrorCapitalizacionCuentaDto(
                    cuenta.CuentaAhorroId,
                    CodigosError.Aho007,
                    "Una cuenta cancelada no admite capitalización de intereses."));
                continue;
            }

            if (cuentaDominio.Contrato?.VersionProductoId != cuenta.VersionProductoId)
            {
                errores.Add(new ErrorCapitalizacionCuentaDto(
                    cuenta.CuentaAhorroId,
                    "E-AHO-CONTRATO",
                    "El movimiento no corresponde a la versión contratada."));
                continue;
            }

            var contabRes = await contabilizar.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    tipoId.Value,
                    interes,
                    $"Capitalización de intereses período {periodo}",
                    SocioId: cuenta.SocioId,
                    FechaContable: comando.FechaCierreMes,
                    AprobadoPor: null,
                    Partidas:
                    [
                        new PartidaAContabilizar(
                            interes,
                            Componente: "INTERES",
                            ProductoId: cuenta.ProductoId,
                            SocioId: cuenta.SocioId,
                            Referencia: $"CAP-{periodo}"),
                    ],
                    PermitirSesionSistema: sesion.EsSistema),
                ct).ConfigureAwait(false);
            if (contabRes.EsFallo)
            {
                errores.Add(new ErrorCapitalizacionCuentaDto(cuenta.CuentaAhorroId, contabRes.Error.Codigo, contabRes.Error.Mensaje));
                continue;
            }

            var capId = Guid.CreateVersion7();
            var movId = Guid.CreateVersion7();
            var movCapRes = cuentaDominio.CapitalizarInteres(
                movId,
                contabRes.Valor.TransaccionId,
                cuenta.VersionProductoId,
                interes,
                comando.FechaCierreMes);
            if (movCapRes.EsFallo)
            {
                return movCapRes.Error;
            }

            primerId ??= capId;

            await financieros.RegistrarCapitalizacionYMovimiento(
                tx,
                capId,
                cuenta.CuentaAhorroId,
                cuenta.VersionProductoId,
                contabRes.Valor.TransaccionId,
                movId,
                periodo,
                comando.FechaCierreMes,
                interes.Centavos,
                movCapRes.Valor.SaldoResultante.Centavos,
                movCapRes.Valor.SecuenciaMovimiento,
                ct).ConfigureAwait(false);

            capitalizadas++;
            totalCentavos += interes.Centavos;

            // excepción al tope RESU — registra el interés debido y genera alerta
            if (umbralResu is { } umbral)
            {
                var saldoNuevo = cuenta.SaldoContableCentavos + interes.Centavos;
                var alcanzaResu = topeInclusivo ? saldoNuevo >= umbral.Centavos : saldoNuevo > umbral.Centavos;
                if (alcanzaResu)
                {
                    var oficialId = await alertasLavado.ObtenerOficialCumplimientoVigente(tx, comando.FechaCierreMes, ct).ConfigureAwait(false);
                    var senalId = await alertasLavado.ObtenerSenalAlertaPorCodigo(tx, ValidadorLimites.CodigoSenalRechazoTopeResu, ct).ConfigureAwait(false);
                    if (oficialId is { } ofId && senalId is { } sId)
                    {
                        var contraparteId = await alertasLavado.ObtenerContrapartePorSocio(tx, cuenta.SocioId, comando.FechaCierreMes, ct).ConfigureAwait(false);
                        var alertaRes = AlertaLavado.CrearPendiente(
                            Guid.CreateVersion7(),
                            contraparteId,
                            sId,
                            contabRes.Valor.TransaccionId,
                            comando.FechaCierreMes,
                            interes,
                            $"Alerta normativa de capitalización: el período {periodo} llevó el saldo a USD {Dinero.DeCentavos(saldoNuevo)} (>= umbral RESU USD {umbral}); requiere gestión humana con el socio.",
                            ofId);
                        if (alertaRes.EsExito)
                        {
                            await alertasLavado.Insertar(tx, alertaRes.Valor, ct).ConfigureAwait(false);
                            alertasResu++;
                        }
                    }
                }
            }
        }

        var dto = new CapitalizarInteresesDto(
            periodo,
            comando.FechaCierreMes,
            capitalizadas,
            errores.Count,
            totalCentavos,
            alertasResu,
            errores);

        return new SalidaComando<CapitalizarInteresesDto>((primerId ?? comando.ComandoId).ToString("D"), dto);
    }

    private sealed class EstrategiaCapitalizar(
        ServicioCapitalizarIntereses dueno,
        CapitalizarInteresesComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CapitalizarInteresesDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioCapitalizarIntereses.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<CapitalizarInteresesDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueno.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
