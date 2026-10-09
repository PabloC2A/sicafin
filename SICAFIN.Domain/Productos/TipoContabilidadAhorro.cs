namespace SICAFIN.Domain.Productos;

/// <summary>
/// Cómo se contabilizan los movimientos del producto (equiv. AccountingRuleType de Fineract).
/// Fineract admite para ahorro solo los valores 1 a 3 (el devengo inicial, ACCRUAL_UPFRONT, es de créditos).
/// SICAFIN asienta cada movimiento al ocurrir, así que hoy solo se admite <see cref="Caja"/>:
/// <see cref="Ninguna"/> dejaría dinero sin asiento y el devengo llega con el motor de interés (fase 6).
/// </summary>
public enum TipoContabilidadAhorro
{
    Ninguna = 1,
    Caja = 2,
    DevengoPeriodico = 3
}
