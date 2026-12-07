using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="ArticuloNorma"/> (<c>reg_articulo_norma</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>).</summary>
public interface IArticuloNormaRepositorio
{
    Task<ArticuloNorma?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid articuloId,
        CancellationToken ct = default);

    Task<IReadOnlyList<ArticuloNorma>> ListarPorNorma(
        ITransaccionUnidadDeTrabajo tx,
        Guid normaId,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ArticuloNorma articulo,
        CancellationToken ct = default);

    Task ActualizarDerogacion(
        ITransaccionUnidadDeTrabajo tx,
        ArticuloNorma articulo,
        CancellationToken ct = default);
}
