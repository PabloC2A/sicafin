using SICAFIN.Dominio.AuditoriaInterna;

namespace SICAFIN.Aplicacion.Puertos.AuditoriaInterna;

/// <summary>
/// Puerto de persistencia para el seguimiento de planes de acción del módulo D14 Control y auditoría
/// (<c>aud_plan_accion</c>, <c>aud_seguimiento</c>, <c>aud_evidencia</c>; <c>SCRUM-120</c>, <c>ADR-035</c>).
/// </summary>
public interface IPlanAccionAuditoriaRepositorio
{
    /// <summary>Obtiene un hallazgo por su identificador.</summary>
    Task<Hallazgo?> ObtenerHallazgoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid hallazgoId,
        CancellationToken ct = default);

    /// <summary>Verifica si el usuario existe y está activo en <c>aud_usuario</c>.</summary>
    Task<bool> ExisteUsuarioActivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo plan de acción en <c>aud_plan_accion</c>.</summary>
    Task InsertarPlanAccion(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanAccion plan,
        CancellationToken ct = default);

    /// <summary>Obtiene un plan de acción por su identificador.</summary>
    Task<PlanAccion?> ObtenerPlanAccionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planAccionId,
        CancellationToken ct = default);

    /// <summary>Actualiza el estado vigente del plan en <c>aud_plan_accion</c>.</summary>
    Task ActualizarEstadoPlanAccion(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanAccion plan,
        CancellationToken ct = default);

    /// <summary>Inserta un seguimiento en <c>aud_seguimiento</c>.</summary>
    Task InsertarSeguimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        SeguimientoPlanAccion seguimiento,
        CancellationToken ct = default);

    /// <summary>Lista todos los seguimientos asociados a un plan de acción ordenados por fecha e identificador.</summary>
    Task<IReadOnlyList<SeguimientoPlanAccion>> ListarSeguimientosPorPlan(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planAccionId,
        CancellationToken ct = default);

    /// <summary>Lista las evidencias asociadas al hallazgo de un plan de acción.</summary>
    Task<IReadOnlyList<EvidenciaAuditoria>> ListarEvidenciasPorHallazgo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid hallazgoId,
        CancellationToken ct = default);
}
