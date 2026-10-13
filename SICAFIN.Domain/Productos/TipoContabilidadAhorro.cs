namespace SICAFIN.Domain.Productos;

/// <summary>
/// Cómo se contabilizan los movimientos del producto.
/// Para ahorro solo existen los valores 1 a 3 (el devengo inicial es de créditos).
/// SICAFIN asienta cada movimiento al ocurrir, así que hoy solo se admite <see cref="Caja"/>:
/// <see cref="Ninguna"/> dejaría dinero sin asiento, y el interés ya se devenga cada día con el producto en <see cref="Caja"/>.
/// </summary>
public enum TipoContabilidadAhorro
{
    Ninguna = 1,
    Caja = 2,
    DevengoPeriodico = 3
}
