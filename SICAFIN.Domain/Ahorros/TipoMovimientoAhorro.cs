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
    ReversoRetiro = 7,
    /// <summary>Sale dinero de la cuenta hacia otra cuenta de ahorro (la transferencia, lado de la cuenta de origen).</summary>
    TransferenciaSalida = 8,
    /// <summary>Entra dinero a la cuenta desde otra cuenta de ahorro (la transferencia, lado de la cuenta de destino).</summary>
    TransferenciaEntrada = 9,
    /// <summary>La cuenta abandonada entrega todo su saldo al pasivo por cuentas inactivas (escheat): es un débito.</summary>
    Abandono = 10,
    /// <summary>Excedente de los aportes del socio pagado a esta cuenta (<c>DIVIDEND_PAYOUT</c>): es un crédito.</summary>
    Dividendo = 11
}

public static class TipoMovimientoAhorroExtensiones
{
    /// <summary>
    /// ¿El movimiento aumenta el saldo? Depósito e interés suman; retiro, cargo y retención restan. Un tipo nuevo lanza
    /// en vez de contarse en silencio de un lado: el libro no puede calcular un saldo con un signo inventado.
    /// </summary>
    public static bool EsCredito(this TipoMovimientoAhorro tipo) => tipo switch
    {
        TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Interes or TipoMovimientoAhorro.ReversoRetiro
            or TipoMovimientoAhorro.TransferenciaEntrada or TipoMovimientoAhorro.Dividendo => true,
        TipoMovimientoAhorro.Retiro or TipoMovimientoAhorro.Cargo or TipoMovimientoAhorro.Retencion
            or TipoMovimientoAhorro.ReversoDeposito or TipoMovimientoAhorro.TransferenciaSalida
            or TipoMovimientoAhorro.Abandono => false,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de movimiento sin signo definido.")
    };
}
