using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="Norma"/> (<c>reg_norma</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>).</summary>
public interface INormaRepositorio
{
    Task<Norma?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid normaId,
        CancellationToken ct = default);

    Task<IReadOnlyList<Norma>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid? enteId,
        bool soloVigentes,
        DateOnly fechaReferencia,
        CancellationToken ct = default);

    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        Norma norma,
        CancellationToken ct = default);
}
