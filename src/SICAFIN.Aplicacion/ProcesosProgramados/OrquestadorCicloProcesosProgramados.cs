using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.ProcesosProgramados;

/// <summary>
/// Puerto de orquestación del ciclo diario de procesos programados invocado bajo identidad de <c>sistema</c>.
/// </summary>
public interface IOrquestadorCicloProcesosProgramados
{
    /// <summary>Ejecuta los procesos programados pendientes para la fecha operativa indicada.</summary>
    Task EjecutarCicloAsync(DateOnly fechaOperativa, CancellationToken ct = default);
}

/// <summary>
/// Orquestador concreto del ciclo diario de procesos programados sobre la fecha operativa abierta
/// (<c>reg_fecha_operativa</c>), ejecutando los lotes en orden determinista bajo idempotencia diaria
/// de <see cref="PlanificadorProcesos"/> sin cerrar ni avanzar la fecha operativa sin autorización humana.
/// </summary>
public sealed class OrquestadorCicloProcesosProgramados(
    PlanificadorProcesos planificador,
    ServicioDevengarInteresDiario devengoInteres,
    ServicioGenerarMoraYDebitarCuotasVencidas moraYDebito,
    ServicioMarcarCuentasInactivas cuentasInactivas,
    ServicioEvaluarReglasDeCumplimiento reglasCumplimiento,
    ServicioCapitalizarIntereses capitalizarIntereses) : IOrquestadorCicloProcesosProgramados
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
                }
            ));
        }

        foreach (var (codigo, accion) in pasos)
        {
            _ = await planificador.EjecutarLote(
                codigo,
                fechaOperativa,
                [codigo],
                static k => k,
                (_, token) => accion(token),
                ct: ct).ConfigureAwait(false);
        }
    }

    private static Resultado ConvertirAResultado(bool esFallo, string? codigo, string? mensaje) =>
        esFallo
            ? Error.Funcional(codigo ?? "E-COB-PASO", mensaje ?? "Falló la ejecución de un paso programado.")
            : Resultado.Exito();
}
