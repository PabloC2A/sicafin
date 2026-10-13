namespace SICAFIN.Domain.Caja;

/// <summary>
/// Tipos de movimiento de efectivo de la ventanilla: apertura, entrada, salida y cierre.
/// </summary>
public enum TipoMovimientoCaja
{
    /// <summary>Fondo inicial al abrir el turno.</summary>
    Apertura = 1,
    /// <summary>Dinero que entra: depósitos, cobros.</summary>
    Entrada = 2,
    /// <summary>Dinero que sale: retiros, desembolsos.</summary>
    Salida = 3,
    /// <summary>Corrección firmada (+/-) con descripción obligatoria.</summary>
    Ajuste = 4
}
