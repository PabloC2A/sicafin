using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.ProcesosProgramados;

/// <summary>Error aislado de un elemento individual durante una ejecución programada (<c>SCRUM-86</c> CA-4, RNF-13).</summary>
public sealed record ErrorElementoProceso(string ClaveElemento, string CodigoError, string Mensaje);

/// <summary>Informe final de una ejecución administrada por <see cref="PlanificadorProcesos"/> (<c>SCRUM-86</c>).</summary>
public sealed record ResultadoEjecucionProceso(
    Guid EjecucionId,
    string ProcesoCodigo,
    DateOnly FechaNegocio,
    string EstadoFinal,
    bool YaEstabaCompletada,
    bool RespaldoVerificado,
    int Reintentos,
    int RegistrosProcesados,
    int RegistrosFallidos,
    IReadOnlyList<ErrorElementoProceso> Errores);

/// <summary>
/// Planificador de procesos programados (<c>SCRUM-86</c>, <c>SD-D15.C</c>, <c>ES-28</c>):
/// reclama ejecución única por <c>(proceso_codigo, fecha_negocio)</c>, exige respaldo previo (<c>RNF-12</c>),
/// aísla fallos por registro (<c>RNF-13</c>) y gestiona el cierre/apertura atómica de fecha operativa.
/// </summary>
public sealed class PlanificadorProcesos(
    IUnidadDeTrabajo unidadDeTrabajo,
    IRegistroEjecuciones registro,
    ISesion sesion,
    TimeProvider reloj)
{
    private static Error ErrorProcesoEnCurso =>
        Error.Funcional("E-PROCESO-EN-CURSO", "El proceso ya se está ejecutando para la fecha indicada.");

    /// <summary>
    /// Ejecuta un lote de elementos con idempotencia por día, verificación de respaldo y aislamiento de fallos por registro.
    /// </summary>
    public async Task<Resultado<ResultadoEjecucionProceso>> EjecutarLote<TElemento>(
        string procesoCodigo,
        DateOnly fechaNegocio,
        IReadOnlyList<TElemento> elementos,
        Func<TElemento, string> obtenerClave,
        Func<TElemento, CancellationToken, Task<Resultado>> procesarElemento,
        Func<CancellationToken, Task<Resultado>>? ejecutarRespaldoPrevio = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(procesoCodigo);
        ArgumentNullException.ThrowIfNull(elementos);
        ArgumentNullException.ThrowIfNull(obtenerClave);
        ArgumentNullException.ThrowIfNull(procesarElemento);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } usuarioSistemaId || usuarioSistemaId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una identidad de sistema autenticada para ejecutar procesos programados.");
        }

        EjecucionProcesoReclamada ejecucion;
        await using (var txReclamo = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false))
        {
            ejecucion = await registro.ReclamarEjecucionUnica(
                txReclamo,
                procesoCodigo,
                fechaNegocio,
                usuarioSistemaId,
                reloj.GetUtcNow(),
                ct).ConfigureAwait(false);
            if (ejecucion.EnCursoPorOtraEjecucion)
            {
                return ErrorProcesoEnCurso;
            }

            var conf = await txReclamo.Confirmar(ct).ConfigureAwait(false);
            if (conf.EsFallo)
            {
                return conf.Error;
            }
        }

        if (ejecucion.YaCompletada)
        {
            return new ResultadoEjecucionProceso(
                ejecucion.EjecucionId,
                ejecucion.ProcesoCodigo,
                ejecucion.FechaNegocio,
                ejecucion.Estado,
                YaEstabaCompletada: true,
                ejecucion.RespaldoVerificado,
                ejecucion.Reintentos,
                ejecucion.RegistrosProcesados,
                ejecucion.RegistrosFallidos,
                []);
        }

        return await EjecutarReclamo(ejecucion.EjecucionId,
            () => ProcesarLote(ejecucion, elementos, obtenerClave, procesarElemento, ejecutarRespaldoPrevio, ct)).ConfigureAwait(false);
    }

    private async Task<Resultado<ResultadoEjecucionProceso>> ProcesarLote<TElemento>(
        EjecucionProcesoReclamada ejecucion,
        IReadOnlyList<TElemento> elementos,
        Func<TElemento, string> obtenerClave,
        Func<TElemento, CancellationToken, Task<Resultado>> procesarElemento,
        Func<CancellationToken, Task<Resultado>>? ejecutarRespaldoPrevio,
        CancellationToken ct)
    {
        var respaldoOk = ejecucion.RespaldoVerificado;
        if (!respaldoOk && ejecutarRespaldoPrevio is not null)
        {
            var respRes = await ejecutarRespaldoPrevio(ct).ConfigureAwait(false);
            if (respRes.EsFallo)
            {
                return respRes.Error;
            }

            await using var txResp = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            await registro.MarcarRespaldoVerificado(txResp, ejecucion.EjecucionId, ct).ConfigureAwait(false);
            var confResp = await txResp.Confirmar(ct).ConfigureAwait(false);
            if (confResp.EsFallo)
            {
                return confResp.Error;
            }

            respaldoOk = true;
        }

        var procesados = 0;
        var errores = new List<ErrorElementoProceso>();
        var puntoPrevio = ejecucion.PuntoReanudacion;
        var ultimoPunto = puntoPrevio;
        var reanudando = !string.IsNullOrWhiteSpace(puntoPrevio)
            && elementos.Any(e => string.Equals(obtenerClave(e), puntoPrevio, StringComparison.Ordinal));
        var intervaloCheckpoint = Math.Clamp(elementos.Count / 10, 1, 100);
        var pendientesCheckpoint = 0;

        try
        {
            foreach (var elemento in elementos)
            {
                var clave = obtenerClave(elemento);
                if (reanudando)
                {
                    if (string.Equals(clave, puntoPrevio, StringComparison.Ordinal))
                    {
                        reanudando = false;
                    }

                    continue;
                }

                try
                {
                    var r = await procesarElemento(elemento, ct).ConfigureAwait(false);
                    if (r.EsExito)
                    {
                        procesados++;
                    }
                    else
                    {
                        errores.Add(new ErrorElementoProceso(clave, r.Error.Codigo, r.Error.Mensaje));
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    errores.Add(new ErrorElementoProceso(clave, "E-D15-ELEMENTO-FALLO", ex.Message));
                }

                ultimoPunto = clave;
                pendientesCheckpoint++;
                if (pendientesCheckpoint >= intervaloCheckpoint)
                {
                    await GuardarProgresoIntermedioAsync(ejecucion.EjecucionId, ultimoPunto, procesados, errores.Count, ct)
                        .ConfigureAwait(false);
                    pendientesCheckpoint = 0;
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (pendientesCheckpoint > 0 && !string.IsNullOrWhiteSpace(ultimoPunto))
            {
                await GuardarProgresoIntermedioAsync(
                    ejecucion.EjecucionId,
                    ultimoPunto,
                    procesados,
                    errores.Count,
                    CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }

        var estadoFinal = errores.Count == 0 ? "COMPLETADO" : "COMPLETADO_CON_ERRORES";
        var resumen = errores.Count == 0
            ? $"Completado sin errores ({procesados} registros)."
            : $"Completado con errores: {procesados} exitosos, {errores.Count} fallidos.";

        await using (var txFin = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false))
        {
            await registro.ActualizarProgreso(txFin, ejecucion.EjecucionId, ultimoPunto, procesados, errores.Count, ct)
                .ConfigureAwait(false);
            await registro.FinalizarEjecucion(
                txFin,
                ejecucion.EjecucionId,
                estadoFinal,
                procesados,
                errores.Count,
                resumen,
                reloj.GetUtcNow(),
                ct).ConfigureAwait(false);
            var confFin = await txFin.Confirmar(ct).ConfigureAwait(false);
            if (confFin.EsFallo)
            {
                return confFin.Error;
            }
        }

        return new ResultadoEjecucionProceso(
            ejecucion.EjecucionId,
            ejecucion.ProcesoCodigo,
            ejecucion.FechaNegocio,
            estadoFinal,
            YaEstabaCompletada: false,
            respaldoOk,
            ejecucion.Reintentos,
            procesados,
            errores.Count,
            errores);
    }

    /// <summary>
    /// Orquesta el cierre diario de fecha operativa (<c>SD-D15.C</c>, <c>ES-28</c>, <c>SCRUM-86</c> CA-6):
    /// marca <c>EN_CIERRE</c>, verifica respaldo, ejecuta los pasos del cierre y cierra/abre la siguiente fecha
    /// en la misma unidad de trabajo. Ante fallo bloqueante conserva la fecha y permite reanudar sin duplicar.
    /// </summary>
    public async Task<Resultado<ResultadoEjecucionProceso>> EjecutarCierreDiario(
        DateOnly fechaNegocio,
        Func<CancellationToken, Task<Resultado>> ejecutarRespaldoPrevio,
        Func<CancellationToken, Task<Resultado>> ejecutarProcesosCierre,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ejecutarRespaldoPrevio);
        ArgumentNullException.ThrowIfNull(ejecutarProcesosCierre);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } usuarioSistemaId || usuarioSistemaId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una identidad de sistema autenticada para ejecutar el cierre diario.");
        }

        const string codigoCierre = "CIERRE_DIARIO";
        EjecucionProcesoReclamada ejecucion;
        await using (var txIni = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false))
        {
            ejecucion = await registro.ReclamarEjecucionUnica(
                txIni,
                codigoCierre,
                fechaNegocio,
                usuarioSistemaId,
                reloj.GetUtcNow(),
                ct).ConfigureAwait(false);
            if (ejecucion.EnCursoPorOtraEjecucion)
            {
                return ErrorProcesoEnCurso;
            }

            if (!ejecucion.YaCompletada)
            {
                var marcada = await registro.MarcarFechaOperativaEnCierre(txIni, fechaNegocio, ejecucion.EjecucionId, ct)
                    .ConfigureAwait(false);
                if (!marcada)
                {
                    await txIni.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-REG-FECHA-NO-ABIERTA",
                        $"La fecha operativa {fechaNegocio:yyyy-MM-dd} no se encuentra abierta para ejecutar el cierre diario.");
                }
            }

            var conf = await txIni.Confirmar(ct).ConfigureAwait(false);
            if (conf.EsFallo)
            {
                return conf.Error;
            }
        }

        if (ejecucion.YaCompletada)
        {
            return new ResultadoEjecucionProceso(
                ejecucion.EjecucionId,
                codigoCierre,
                fechaNegocio,
                ejecucion.Estado,
                YaEstabaCompletada: true,
                ejecucion.RespaldoVerificado,
                ejecucion.Reintentos,
                ejecucion.RegistrosProcesados,
                ejecucion.RegistrosFallidos,
                []);
        }

        return await EjecutarReclamo(ejecucion.EjecucionId,
            () => ProcesarCierre(ejecucion, usuarioSistemaId, ejecutarRespaldoPrevio, ejecutarProcesosCierre, ct)).ConfigureAwait(false);
    }

    private async Task<Resultado<ResultadoEjecucionProceso>> ProcesarCierre(
        EjecucionProcesoReclamada ejecucion,
        Guid usuarioSistemaId,
        Func<CancellationToken, Task<Resultado>> ejecutarRespaldoPrevio,
        Func<CancellationToken, Task<Resultado>> ejecutarProcesosCierre,
        CancellationToken ct)
    {
        var fechaNegocio = ejecucion.FechaNegocio;
        var respRes = await ejecutarRespaldoPrevio(ct).ConfigureAwait(false);
        if (respRes.EsFallo)
        {
            return respRes.Error;
        }

        await using (var txResp = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false))
        {
            await registro.MarcarRespaldoVerificado(txResp, ejecucion.EjecucionId, ct).ConfigureAwait(false);
            var confResp = await txResp.Confirmar(ct).ConfigureAwait(false);
            if (confResp.EsFallo)
            {
                return confResp.Error;
            }
        }

        var procRes = await ejecutarProcesosCierre(ct).ConfigureAwait(false);
        if (procRes.EsFallo)
        {
            return procRes.Error;
        }

        await using (var txCierre = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false))
        {
            await registro.CerrarYAbrirSiguienteFechaOperativa(
                txCierre,
                fechaNegocio,
                fechaNegocio.AddDays(1),
                usuarioSistemaId,
                ejecucion.EjecucionId,
                reloj.GetUtcNow(),
                ct).ConfigureAwait(false);
            await registro.FinalizarEjecucion(
                txCierre,
                ejecucion.EjecucionId,
                "COMPLETADO",
                1,
                0,
                $"Cierre diario completado para {fechaNegocio:yyyy-MM-dd}; abierta {fechaNegocio.AddDays(1):yyyy-MM-dd}.",
                reloj.GetUtcNow(),
                ct).ConfigureAwait(false);
            var confCierre = await txCierre.Confirmar(ct).ConfigureAwait(false);
            if (confCierre.EsFallo)
            {
                return confCierre.Error;
            }
        }

        return new ResultadoEjecucionProceso(
            ejecucion.EjecucionId,
            ejecucion.ProcesoCodigo,
            fechaNegocio,
            "COMPLETADO",
            YaEstabaCompletada: false,
            RespaldoVerificado: true,
            ejecucion.Reintentos,
            1,
            0,
            []);
    }

    private async Task<Resultado<ResultadoEjecucionProceso>> EjecutarReclamo(
        Guid ejecucionId,
        Func<Task<Resultado<ResultadoEjecucionProceso>>> ejecutar)
    {
        var finalizado = false;
        Resultado<ResultadoEjecucionProceso> resultado;
        Error? errorRegistro = null;
        var detalle = "Se interrumpió la ejecución del proceso.";
        try
        {
            resultado = await ejecutar().ConfigureAwait(false);
            finalizado = resultado.EsExito;
            if (!finalizado)
            {
                detalle = resultado.Error.Mensaje;
            }
        }
        finally
        {
            if (!finalizado)
            {
                // La cancelación del trabajo no debe cancelar el registro de su finalización.
                await using var tx = await unidadDeTrabajo.Iniciar(CancellationToken.None).ConfigureAwait(false);
                await registro.FinalizarEjecucion(tx, ejecucionId, "FALLIDO", 0, 1, detalle, reloj.GetUtcNow(), CancellationToken.None)
                    .ConfigureAwait(false);
                var confirmado = await tx.Confirmar(CancellationToken.None).ConfigureAwait(false);
                if (confirmado.EsFallo)
                {
                    errorRegistro = confirmado.Error;
                }
            }
        }

        return errorRegistro is null ? resultado : errorRegistro;
    }

    private async Task GuardarProgresoIntermedioAsync(
        Guid ejecucionId,
        string? puntoReanudacion,
        int procesados,
        int fallidos,
        CancellationToken ct)
    {
        await using var txProgreso = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        await registro.ActualizarProgreso(txProgreso, ejecucionId, puntoReanudacion, procesados, fallidos, ct)
            .ConfigureAwait(false);
        _ = await txProgreso.Confirmar(ct).ConfigureAwait(false);
    }
}
