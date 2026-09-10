using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Amarre producto de colocación → canasta de mora (equiv. BucketMappings de
/// Fineract): cada producto califica en su escalera SEPS. El FK es el mapeo.
/// </summary>
public sealed class MapeoProductoCanasta : EntidadBase
{
    public Guid ProductoCreditoId { get; private set; }
    public Guid CanastaId { get; private set; }

    private MapeoProductoCanasta() { }

    public static MapeoProductoCanasta Crear(Guid productoCreditoId, Guid canastaId)
    {
        if (productoCreditoId == Guid.Empty)
            throw new DomainException("El producto de crédito es obligatorio.");
        if (canastaId == Guid.Empty)
            throw new DomainException("La canasta de mora es obligatoria.");

        return new MapeoProductoCanasta { ProductoCreditoId = productoCreditoId, CanastaId = canastaId };
    }
}
