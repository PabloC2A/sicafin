namespace SICAFIN.Domain.Aportes;

public enum TipoMovimientoAporte
{
    Compra = 1,
    Devolucion = 2,
    /// <summary>Excedente anual de asamblea acreditado al socio.</summary>
    Dividendo = 3,
    /// <summary>Entrega del excedente por ventanilla (o capitalización).</summary>
    PagoDividendo = 4
}
