namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Cuánto lleva la cuenta sin mover dinero, según el seguimiento de inactividad de su producto. Es independiente del
/// bloqueo: una cuenta puede estar inactiva y bloqueada. Un depósito, un retiro o una transferencia la devuelven a
/// <see cref="Normal"/>; el abandono cierra la cuenta.
/// </summary>
public enum ActividadDeCuenta
{
    /// <summary>Con movimiento reciente o sin seguimiento de inactividad.</summary>
    Normal = 1,

    /// <summary>Superó los días sin movimiento para ser inactiva (<c>INACTIVE</c>).</summary>
    Inactiva = 2,

    /// <summary>Superó los días para ser dormida (<c>DORMANT</c>); solo desde inactiva.</summary>
    Dormida = 3,

    /// <summary>
    /// Superó los días para ser abandonada (<c>ESCHEAT</c>): la cuenta se cerró y su saldo pasó al pasivo por cuentas
    /// inactivas (fondos no reclamados).
    /// </summary>
    Abandonada = 4
}
