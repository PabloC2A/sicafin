using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.ProcesosProgramados;

/// <summary>
/// Puerto de orquestación del ciclo diario de procesos programados invocado bajo identidad de <c>sistema</c>.
/// </summary>
public interface IOrquestadorCicloProcesosProgramados
{
    /// <summary>Ejecuta el ciclo diario completo de procesos programados para la fecha operativa indicada.</summary>
    Task EjecutarCicloAsync(DateOnly fechaOperativa, CancellationToken ct = default);

    /// <summary>
    /// Ejecuta únicamente los procesos seguros durante la jornada operativa <c>ABIERTA</c>, sin marcar como
     /// completados el devengo diario ni la capitalización mensual antes del cierre del día.
    /// </summary>
    Task EjecutarCicloIntraDiaAsync(DateOnly fechaOperativa, CancellationToken ct = default) =>
        EjecutarCicloAsync(fechaOperativa, ct);

    /// <summary>
    /// Ejecuta el cierre diario formal vía <see cref="PlanificadorProcesos.EjecutarCierreDiario"/>,
    /// incluyendo el devengo diario y la capitalización mensual al cierre del día.
    /// </summary>
    Task<Resultado<ResultadoEjecucionProceso>> EjecutarCierreDiarioAsync(
        DateOnly fechaOperativa,
        Func<CancellationToken, Task<Resultado>> ejecutarRespaldoPrevio,
        CancellationToken ct = default) =>
        Task.FromResult<Resultado<ResultadoEjecucionProceso>>(
            Error.Tecnico("E-COB-CIERRE-NO-SOPORTADO", "El orquestador no implementa EjecutarCierreDiarioAsync."));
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
    public Task EjecutarCicloAsync(DateOnly fechaOperativa, CancellationToken ct = default) =>
        EjecutarPasosAsync(fechaOperativa, incluirDevengoYCapitalizacion: true, fallarSiElementoFalla: false, ct);

    /// <inheritdoc />
    public Task EjecutarCicloIntraDiaAsync(DateOnly fechaOperativa, CancellationToken ct = default) =>
        EjecutarPasosAsync(fechaOperativa, incluirDevengoYCapitalizacion: false, fallarSiElementoFalla: false, ct);

    /// <inheritdoc />
    public Task<Resultado<ResultadoEjecucionProceso>> EjecutarCierreDiarioAsync(
        DateOnly fechaOperativa,
        Func<CancellationToken, Task<Resultado>> ejecutarRespaldoPrevio,
        CancellationToken ct = default) =>
        planificador.EjecutarCierreDiario(
            fechaOperativa,
            ejecutarRespaldoPrevio,
            token => EjecutarPasosAsync(fechaOperativa, incluirDevengoYCapitalizacion: true, fallarSiElementoFalla: true, token),
            ct);

    private async Task<Resultado> EjecutarPasosAsync(
        DateOnly fechaOperativa,
        bool incluirDevengoYCapitalizacion,
        bool fallarSiElementoFalla,
        CancellationToken ct)
    {
        var pasos = new List<(string Codigo, Func<CancellationToken, Task<Resultado>> Accion)>();
        if (incluirDevengoYCapitalizacion)
        {
            pasos.Add((
                ProcesoDevengoDiario,
                async token =>
                {
                    var r = await devengoInteres.DevengarDia(
                        new DevengarInteresDiarioComando(Guid.CreateVersion7(), fechaOperativa),
                        token).ConfigureAwait(false);
                    return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
                }
            ));
        }

        pasos.Add((
            ProcesoMoraYDebito,
            async token =>
            {
                var r = await moraYDebito.ProcesarVencidas(
                    new GenerarMoraYDebitarCuotasComando(Guid.CreateVersion7(), fechaOperativa),
                    token).ConfigureAwait(false);
                return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
            }
        ));
        pasos.Add((
            ProcesoCuentasInactivas,
            async token =>
            {
                var r = await cuentasInactivas.MarcarInactivas(
                    new MarcarCuentasInactivasComando(Guid.CreateVersion7(), fechaOperativa),
                    token).ConfigureAwait(false);
                return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
            }
        ));
        pasos.Add((
            ProcesoCumplimiento,
            async token =>
            {
                var r = await reglasCumplimiento.EvaluarReglas(
                    new EvaluarReglasDeCumplimientoComando(Guid.CreateVersion7(), fechaOperativa),
                    token).ConfigureAwait(false);
                return ConvertirAResultado(r.EsFallo, r.Error?.Codigo, r.Error?.Mensaje);
            }
        ));

        if (incluirDevengoYCapitalizacion && fechaOperativa.AddDays(1).Month != fechaOperativa.Month)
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
            var lote = await planificador.EjecutarLote(
                codigo,
                fechaOperativa,
                [codigo],
                static k => k,
                (_, token) => accion(token),
                ct: ct).ConfigureAwait(false);
            if (lote.EsFallo)
            {
                return lote.Error;
            }

            if (fallarSiElementoFalla && lote.Valor.RegistrosFallidos > 0 && lote.Valor.Errores.Count > 0)
            {
                var err = lote.Valor.Errores[0];
                return Error.Funcional(err.CodigoError, err.Mensaje);
            }
        }

        return Resultado.Exito();
    }

    private static Resultado ConvertirAResultado(bool esFallo, string? codigo, string? mensaje) =>
        esFallo
            ? Error.Funcional(codigo ?? "E-COB-PASO", mensaje ?? "Falló la ejecución de un paso programado.")
            : Resultado.Exito();
}
