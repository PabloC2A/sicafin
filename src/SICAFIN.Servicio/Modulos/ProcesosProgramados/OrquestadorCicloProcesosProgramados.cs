using Microsoft.Extensions.Logging;
using SICAFIN.Aplicacion.ProcesosProgramados;
using SICAFIN.Dominio.Comun;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ProcesosProgramados;

/// <summary>
/// Orquestador concreto del ciclo diario de procesos programados (COB) sobre la fecha operativa abierta
/// (<c>reg_fecha_operativa</c>), ejecutando los lotes en orden determinista bajo idempotencia diaria
/// de <see cref="PlanificadorProcesos"/> sin cerrar ni avanzar la fecha de forma autónoma (<c>DEC-43</c>).
/// </summary>
public sealed partial class OrquestadorCicloProcesosProgramados(
    PlanificadorProcesos planificador,
    ServicioDevengarInteresDiario devengoInteres,
    ServicioGenerarMoraYDebitarCuotasVencidas moraYDebito,
    ServicioMarcarCuentasInactivas cuentasInactivas,
    ServicioEvaluarReglasDeCumplimiento reglasCumplimiento,
    ServicioCapitalizarIntereses capitalizarIntereses,
    ILogger<OrquestadorCicloProcesosProgramados> logger) : IOrquestadorCicloProcesosProgramados
{
    private const string ProcesoDevengoDiario = "COB_DEVENGO_INTERES_DIARIO";
    private const string ProcesoMoraYDebito = "COB_MORA_Y_DEBITO_CUOTAS";
    private const string ProcesoCuentasInactivas = "COB_CUENTAS_INACTIVAS";
    private const string ProcesoCumplimiento = "COB_EVALUAR_CUMPLIMIENTO";
    private const string ProcesoCapitalizacionMensual = "COB_CAPITALIZACION_MENSUAL";

    /// <inheritdoc />
    public async Task EjecutarCicloAsync(DateOnly fechaOperativa, CancellationToken ct = default)
    {
        var pasos = new List<(string Codigo, Func<CancellationToken, Task<Resultado>> Accion)>
        {
            (
                ProcesoDevengoDiario,
                async token =>
                {
                    var r = await devengoInteres.DevengarDia(
                        new DevengarInteresDiarioComando(Guid.CreateVersion7(), fechaOperativa),
                        token).ConfigureAwait(false);
                    return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
                }
            ),
            (
                ProcesoMoraYDebito,
                async token =>
                {
                    var r = await moraYDebito.ProcesarVencidas(
                        new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fechaOperativa),
                        token).ConfigureAwait(false);
                    return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
                }
            ),
            (
                ProcesoCuentasInactivas,
                async token =>
                {
                    var r = await cuentasInactivas.MarcarInactivas(
                        new MarcarCuentasInactivasComando(Guid.CreateVersion7(), fechaOperativa),
                        token).ConfigureAwait(false);
                    return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
                }
            ),
            (
                ProcesoCumplimiento,
                async token =>
                {
                    var r = await reglasCumplimiento.EvaluarReglas(
                        new EvaluarReglasDeCumplimientoComando(Guid.CreateVersion7(), fechaOperativa),
                        token).ConfigureAwait(false);
                    return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
                }
            ),
        };

        if (fechaOperativa.AddDays(1).Month != fechaOperativa.Month)
        {
            pasos.Add((
                ProcesoCapitalizacionMensual,
                async token =>
                {
                    var r = await capitalizarIntereses.CapitalizarMes(
                        new CapitalizarInteresesComando(Guid.CreateVersion7(), fechaOperativa),
                        token).ConfigureAwait(false);
                    return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
                }));
        }

        foreach (var (codigo, accion) in pasos)
        {
            var ejecucion = await planificador.EjecutarLote(
                codigo,
                fechaOperativa,
                [codigo],
                static k => k,
                (_, token) => accion(token),
                ct: ct).ConfigureAwait(false);

            if (ejecucion.EsFallo)
            {
                LogPasoFallido(logger, codigo, fechaOperativa, ejecucion.Error.Codigo);
            }
        }
    }

    private static Resultado ConvertirAResultado(bool esFallo, string? codigo, string? mensaje) =>
        esFallo
            ? Error.Funcional(codigo ?? "E-COB-PASO", mensaje ?? "Falló la ejecución de un paso programado.")
            : Resultado.Exito();

    [LoggerMessage(
        EventId = 6012,
        Level = LogLevel.Warning,
        Message = "Paso programado {Proceso} para {FechaOperativa} finalizó con código {CodigoError}.")]
    private static partial void LogPasoFallido(
        ILogger logger,
        string proceso,
        DateOnly fechaOperativa,
        string codigoError);
}
