namespace SICAFIN.Domain.Productos;

/// <summary>
/// Subconjunto de tipos de SavingsProduct: vista (retiro libre),
/// plazo fijo (tasa mayor, retiro al vencimiento) y programado (meta).
/// </summary>
public enum TipoProductoAhorro
{
    Vista = 1,
    PlazoFijo = 2,
    Programado = 3
}
