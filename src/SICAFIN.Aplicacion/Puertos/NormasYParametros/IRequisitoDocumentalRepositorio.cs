using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para los requisitos documentales de productos de crédito
/// (<c>cre_requisito_documental</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>, <c>ADR-035</c>).
/// </summary>
public interface IRequisitoDocumentalRepositorio
{
    /// <summary>Verifica si un producto de crédito existe en <c>cre_producto_credito</c>.</summary>
    Task<bool> ExisteProductoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Lista los requisitos documentales configurados para un producto de crédito.</summary>
    Task<IReadOnlyList<RequisitoDocumental>> ListarPorProducto(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Inserta un lote de requisitos documentales en <c>cre_requisito_documental</c>.</summary>
    Task InsertarLote(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<RequisitoDocumental> requisitos,
        CancellationToken ct = default);
}
