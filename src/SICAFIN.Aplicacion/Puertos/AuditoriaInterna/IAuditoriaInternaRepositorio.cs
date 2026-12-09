using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Aplicacion.Puertos.AuditoriaInterna;

/// <summary>
/// Puerto de persistencia del módulo D14 Control y auditoría para <c>aud_auditor</c>,
/// <c>aud_plan_trabajo_control</c>, <c>aud_auditoria</c>, <c>aud_hallazgo</c>, <c>aud_evidencia</c>
/// y <c>aud_verificacion_independiente_pla</c> (<c>SCRUM-119</c>, <c>ADR-035</c>).
/// </summary>
public interface IAuditoriaInternaRepositorio
{
    /// <summary>Verifica si existe la persona indicada en <c>per_persona</c>.</summary>
    Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>
    /// Verifica si la persona posee un usuario activo con algún rol operativo incompatible con
    /// <c>AUDITOR</c> según <c>aud_incompatibilidad_rol</c> (<c>DEC-89</c>, <c>DEC-103</c>).
    /// </summary>
    Task<bool> PersonaTieneRolOperativoIncompatible(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene un auditor por su identificador.</summary>
    Task<Auditor?> ObtenerAuditorPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditorId,
        CancellationToken ct = default);

    /// <summary>Obtiene el auditor registrado para una persona, si existe.</summary>
    Task<Auditor?> ObtenerAuditorPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo registro en <c>aud_auditor</c>.</summary>
    Task InsertarAuditor(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditor auditor,
        CancellationToken ct = default);

    /// <summary>Actualiza tipo y registro de calificación SEPS en <c>aud_auditor</c>.</summary>
    Task ActualizarAuditor(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditor auditor,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo plan de trabajo en <c>aud_plan_trabajo_control</c>.</summary>
    Task InsertarPlanTrabajo(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanTrabajoControl plan,
        CancellationToken ct = default);

    /// <summary>Obtiene un plan de trabajo de control por su identificador.</summary>
    Task<PlanTrabajoControl?> ObtenerPlanTrabajoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planControlId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva auditoría en <c>aud_auditoria</c>.</summary>
    Task InsertarAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditoria auditoria,
        CancellationToken ct = default);

    /// <summary>Obtiene una auditoría por su identificador.</summary>
    Task<Auditoria?> ObtenerAuditoriaPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default);

    /// <summary>Actualiza únicamente <c>periodo_hasta</c>, <c>opinion</c> y <c>archivo_informe_id</c> en <c>aud_auditoria</c>.</summary>
    Task ActualizarInformeAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditoria auditoria,
        CancellationToken ct = default);

    /// <summary>Inserta un hallazgo en <c>aud_hallazgo</c>.</summary>
    Task InsertarHallazgo(
        ITransaccionUnidadDeTrabajo transaccion,
        Hallazgo hallazgo,
        CancellationToken ct = default);

    /// <summary>Inserta una evidencia documental en <c>aud_evidencia</c>.</summary>
    Task InsertarEvidencia(
        ITransaccionUnidadDeTrabajo transaccion,
        EvidenciaAuditoria evidencia,
        CancellationToken ct = default);

    /// <summary>Lista todos los hallazgos registrados para una auditoría.</summary>
    Task<IReadOnlyList<Hallazgo>> ListarHallazgosPorAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default);

    /// <summary>Lista todas las evidencias registradas para los hallazgos de una auditoría.</summary>
    Task<IReadOnlyList<EvidenciaAuditoria>> ListarEvidenciasPorAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default);

    /// <summary>Inserta una verificación independiente PLA en <c>aud_verificacion_independiente_pla</c>.</summary>
    Task InsertarVerificacionPla(
        ITransaccionUnidadDeTrabajo transaccion,
        VerificacionIndependientePla verificacion,
        CancellationToken ct = default);

    /// <summary>Obtiene la verificación independiente PLA vinculada a una auditoría, si existe.</summary>
    Task<VerificacionIndependientePla?> ObtenerVerificacionPlaPorAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe el artículo normativo en <c>reg_articulo_norma</c>.</summary>
    Task<bool> ExisteArticuloNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid articuloId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe el archivo digital en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);
}
