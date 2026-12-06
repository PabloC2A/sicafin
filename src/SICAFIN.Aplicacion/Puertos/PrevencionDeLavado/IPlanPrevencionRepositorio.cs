using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>
/// Puerto de persistencia transaccional para planes anuales y capacitaciones PLA
/// (<c>pla_plan_anual_pla</c>, <c>pla_capacitacion_pla</c>, <c>pla_asistencia_capacitacion</c>;
/// <c>SCRUM-112 / CU-D11.5</c>, <c>ADR-035</c>).
/// </summary>
public interface IPlanPrevencionRepositorio
{
    Task<PlanAnualPla?> ObtenerPlanPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planPlaId,
        CancellationToken ct = default);

    Task<PlanAnualPla?> ObtenerPlanPorAnio(
        ITransaccionUnidadDeTrabajo transaccion,
        int anio,
        CancellationToken ct = default);

    Task<IReadOnlyList<PlanAnualPla>> ListarPlanes(
        ITransaccionUnidadDeTrabajo transaccion,
        int? anio,
        int limite,
        CancellationToken ct = default);

    Task InsertarPlan(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanAnualPla plan,
        CancellationToken ct = default);

    Task InsertarCapacitacion(
        ITransaccionUnidadDeTrabajo transaccion,
        CapacitacionPla capacitacion,
        CancellationToken ct = default);

    Task<IReadOnlyList<CapacitacionPla>> ListarCapacitacionesPorPlan(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planPlaId,
        CancellationToken ct = default);

    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task<DateOnly?> ObtenerFechaUltimaRevisionManualPla(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task<bool> ExisteResolucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    Task<bool> ExisteContraparte(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid contraparteId,
        CancellationToken ct = default);
}
