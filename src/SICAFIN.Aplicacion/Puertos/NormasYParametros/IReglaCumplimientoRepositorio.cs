using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="ReglaCumplimiento"/> (<c>reg_regla_cumplimiento</c>; <c>SCRUM-96</c>).</summary>
public interface IReglaCumplimientoRepositorio
{
    Task<ReglaCumplimiento?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid reglaId,
        CancellationToken ct = default);

    Task<ReglaCumplimiento?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReglaCumplimiento>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid? grupoId,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReglaCumplimiento regla,
        CancellationToken ct = default);

    Task<bool> ExisteParametroNormativo(
        ITransaccionUnidadDeTrabajo tx,
        Guid parametroId,
        CancellationToken ct = default);

    Task<bool> ExisteGrupoCaja(
        ITransaccionUnidadDeTrabajo tx,
        Guid grupoId,
        CancellationToken ct = default);
}
