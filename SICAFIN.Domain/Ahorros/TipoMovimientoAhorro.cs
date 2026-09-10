namespace SICAFIN.Domain.Ahorros;

public enum TipoMovimientoAhorro
{
    Deposito = 1,
    Retiro = 2,
    Interes = 3,
    /// <summary>Costo de mantenimiento/inactividad: descuenta saldo.</summary>
    Cargo = 4,
    /// <summary>Retención SRI sobre el interés ganado.</summary>
    Retencion = 5
}
