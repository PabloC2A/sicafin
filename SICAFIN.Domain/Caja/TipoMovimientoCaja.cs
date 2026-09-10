namespace SICAFIN.Domain.Caja;

/// <summary>
/// Tipos de movimiento de efectivo (= CashierTxnType de Fineract:
/// Allocate/Settle/CashIn/CashOut), adaptados a ventanilla de caja comunal.
/// </summary>
public enum TipoMovimientoCaja
{
    /// <summary>Fondo inicial al abrir el turno (= Allocate).</summary>
    Apertura = 1,
    /// <summary>Dinero que entra: depósitos, cobros (= Cash In).</summary>
    Entrada = 2,
    /// <summary>Dinero que sale: retiros, desembolsos (= Cash Out).</summary>
    Salida = 3,
    /// <summary>Corrección firmada (+/-) con descripción obligatoria.</summary>
    Ajuste = 4
}
