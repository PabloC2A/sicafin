using SICAFIN.Dominio.Credito;

namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>
/// Puerto de lectura y consulta de solicitudes de crédito y su catálogo de requisitos
/// (<c>cre_solicitud_credito</c>, <c>cre_producto_credito</c>, <c>cre_requisito_documental</c>;
/// <c>SCRUM-68</c>, <c>ADR-035</c>).
/// </summary>
public interface ISolicitudCreditoRepositorio
{
    /// <summary>Obtiene una solicitud de crédito por su identificador dentro de la transacción activa.</summary>
    Task<SolicitudCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);

    /// <summary>Obtiene la cantidad de garantes requeridos por el producto de crédito, o <c>null</c> si no existe.</summary>
    Task<int?> ObtenerGarantesRequeridosProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Lista todos los requisitos documentales configurados para el producto indicado.</summary>
    Task<IReadOnlyList<RequisitoDocumental>> ListarRequisitosDocumentalesProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Obtiene un requisito documental por identificador dentro de la transacción activa.</summary>
    Task<RequisitoDocumental?> ObtenerRequisitoDocumentalPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoDocumentalId,
        CancellationToken ct = default);
}
