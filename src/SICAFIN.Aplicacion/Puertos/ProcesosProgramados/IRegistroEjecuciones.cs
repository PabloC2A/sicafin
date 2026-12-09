namespace SICAFIN.Aplicacion.Puertos.ProcesosProgramados;

/// <summary>Estado de una ejecución reclamada en <c>aud_ejecucion_proceso</c> (<c>SCRUM-86</c>).</summary>
public sealed record EjecucionProcesoReclamada(
    Guid EjecucionId,
    string ProcesoCodigo,
    DateOnly FechaNegocio,
    Guid UsuarioSistemaId,
    string Estado,
    int Reintentos,
    string? PuntoReanudacion,
    int RegistrosProcesados,
    int RegistrosFallidos,
    bool RespaldoVerificado,
    bool YaCompletada,
    bool EnCursoPorOtraEjecucion = false);

/// <summary>Puerto de persistencia para <c>aud_ejecucion_proceso</c> y <c>reg_fecha_operativa</c> (<c>SCRUM-86</c>).</summary>
public interface IRegistroEjecuciones
{
    /// <summary>
    /// Reclama la ejecución única para <c>(procesoCodigo, fechaNegocio)</c>; si ya fue completada
    /// devuelve <c>YaCompletada = true</c> sin duplicar efectos (<c>SCRUM-86</c> CA-1, CA-2).
    /// </summary>
    Task<EjecucionProcesoReclamada> ReclamarEjecucionUnica(
        ITransaccionUnidadDeTrabajo tx,
        string procesoCodigo,
        DateOnly fechaNegocio,
        Guid usuarioSistemaId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default);

    /// <summary>Marca <c>respaldo_verificado = 1</c> tras confirmar el respaldo previo (<c>SCRUM-86</c> CA-3).</summary>
    Task MarcarRespaldoVerificado(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejecucionId,
        CancellationToken ct = default);

    /// <summary>Actualiza el avance y punto de reanudación de una ejecución en curso (<c>SCRUM-86</c> CA-2, CA-4).</summary>
    Task ActualizarProgreso(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejecucionId,
        string? puntoReanudacion,
        int registrosProcesados,
        int registrosFallidos,
        CancellationToken ct = default);

    /// <summary>Finaliza la ejecución con estado final, contadores y resumen (<c>SCRUM-86</c> CA-2, CA-4).</summary>
    Task FinalizarEjecucion(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejecucionId,
        string estadoFinal,
        int registrosProcesados,
        int registrosFallidos,
        string? resumen,
        DateTimeOffset finalizadoUtc,
        CancellationToken ct = default);

    /// <summary>Marca la fecha operativa abierta en estado <c>EN_CIERRE</c> (<c>SD-D15.C</c>, <c>ES-28</c>, CA-6).</summary>
    Task<bool> MarcarFechaOperativaEnCierre(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaNegocio,
        Guid ejecucionId,
        CancellationToken ct = default);

    /// <summary>
    /// Cierra <paramref name="fechaActual"/> y abre <paramref name="fechaSiguiente"/> atómicamente en la
    /// misma unidad de trabajo (<c>SD-D15.C</c>, <c>ES-28</c>, CA-6).
    /// </summary>
    Task CerrarYAbrirSiguienteFechaOperativa(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaActual,
        DateOnly fechaSiguiente,
        Guid usuarioSistemaId,
        Guid ejecucionId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default);
}
