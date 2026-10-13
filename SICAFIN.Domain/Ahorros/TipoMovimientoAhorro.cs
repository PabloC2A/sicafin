namespace SICAFIN.Domain.Ahorros;

public enum TipoMovimientoAhorro
{
    Deposito = 1,
    Retiro = 2,
    Interes = 3,
    /// <summary>Costo de mantenimiento/inactividad: descuenta saldo.</summary>
    Cargo = 4,
    /// <summary>Retención SRI sobre el interés ganado.</summary>
    Retencion = 5,
    /// <summary>Deshace un depósito: es un débito que compensa el abono original.</summary>
    ReversoDeposito = 6,
    /// <summary>Deshace un retiro: es un crédito que compensa el débito original.</summary>
    ReversoRetiro = 7
}

public static class TipoMovimientoAhorroExtensiones
{
    /// <summary>
    /// ¿El movimiento aumenta el saldo? Depósito e interés suman; retiro, cargo y retención restan. Un tipo nuevo lanza
    /// en vez de contarse en silencio de un lado: el libro no puede calcular un saldo con un signo inventado.
    /// </summary>
    public static bool EsCredito(this TipoMovimientoAhorro tipo) => tipo switch
    {
        TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Interes or TipoMovimientoAhorro.ReversoRetiro => true,
        TipoMovimientoAhorro.Retiro or TipoMovimientoAhorro.Cargo or TipoMovimientoAhorro.Retencion
            or TipoMovimientoAhorro.ReversoDeposito => false,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de movimiento sin signo definido.")
    };
}
