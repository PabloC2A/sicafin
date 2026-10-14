using System.Collections.Frozen;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Roles contables de las cuentas de ahorro.
/// El producto asigna una cuenta real del plan a cada rol; las operaciones se asientan por rol,
/// no por código de operación.
/// </summary>
public enum RolContableAhorro
{
    /// <summary>Fondos de caja o banco: débito de depósitos y crédito de retiros. Admite canal de pago.</summary>
    ReferenciaFondos = 1,

    /// <summary>Pasivo con los socios: el saldo de sus cuentas.</summary>
    Control = 2,

    /// <summary>Gasto por intereses devengados a favor de los socios (410120 y subcuentas en el CUC).</summary>
    InteresSobreAhorros = 3,

    /// <summary>Ingreso por cargos aplicados a la cuenta.</summary>
    IngresosPorCargos = 4,

    /// <summary>Ingreso por penalidades.</summary>
    IngresosPorPenalidades = 5,

    /// <summary>
    /// Pasivo por intereses causados y no abonados: se acredita con el devengo diario y se debita al abonar (250190 en el
    /// CUC). Su identificador es 17.
    /// </summary>
    InteresCausadoPorPagar = 17,

    /// <summary>Pasivo por transferencias entre cuentas en tránsito.</summary>
    TransferenciasEnSuspenso = 10,

    /// <summary>Activo por el sobregiro concedido.</summary>
    ControlSobregiro = 11,

    /// <summary>Ingreso por intereses cobrados (sobregiro u otros).</summary>
    IngresosPorInteres = 12,

    /// <summary>Gasto por saldos dados de baja.</summary>
    PerdidasDadasDeBaja = 13,

    /// <summary>Pasivo por cuentas inactivas que pasan al Estado (escheat).</summary>
    PasivoPorEscheat = 14
}

public static class RolContableAhorroExtensiones
{
    /// <summary>
    /// Roles que un producto de ahorro debe tener para habilitarse: los que sus flujos usan siempre. El control de sobregiro
    /// solo cuando el producto permite sobregiro, y el pasivo por cuentas inactivas (escheat) solo cuando el producto sigue la
    /// inactividad de sus cuentas, porque es la cuenta a la que pasa el saldo de una cuenta abandonada. Los roles sin flujo
    /// (transferencias en suspenso, ingresos por penalidades, pérdidas dadas de baja) no se exigen hasta que exista el flujo
    /// que los use.
    /// </summary>
    public static IReadOnlyList<RolContableAhorro> Requeridos(
        bool permiteSobregiro, bool seguimientoDeInactividad = false)
    {
        List<RolContableAhorro> roles =
        [
            RolContableAhorro.ReferenciaFondos,
            RolContableAhorro.Control,
            RolContableAhorro.InteresSobreAhorros,
            RolContableAhorro.InteresCausadoPorPagar,
            RolContableAhorro.IngresosPorCargos
        ];
        if (permiteSobregiro)
            roles.Add(RolContableAhorro.ControlSobregiro);
        if (seguimientoDeInactividad)
            roles.Add(RolContableAhorro.PasivoPorEscheat);
        return roles;
    }

    /// <summary>Nombre del rol para quien configura el producto y para los mensajes de error.</summary>
    public static string Nombre(this RolContableAhorro rol) => rol switch
    {
        RolContableAhorro.ReferenciaFondos => "fondos de ahorro (caja o bancos)",
        RolContableAhorro.Control => "depósitos de socios",
        RolContableAhorro.InteresSobreAhorros => "intereses sobre ahorros",
        RolContableAhorro.InteresCausadoPorPagar => "intereses causados por pagar",
        RolContableAhorro.IngresosPorCargos => "ingresos por cargos",
        RolContableAhorro.IngresosPorPenalidades => "ingresos por penalidades",
        RolContableAhorro.TransferenciasEnSuspenso => "transferencias en suspenso",
        RolContableAhorro.ControlSobregiro => "sobregiros concedidos",
        RolContableAhorro.IngresosPorInteres => "ingresos por intereses",
        RolContableAhorro.PerdidasDadasDeBaja => "pérdidas por cuentas dadas de baja",
        RolContableAhorro.PasivoPorEscheat => "pasivo por cuentas inactivas",
        _ => rol.ToString()
    };

    private static readonly FrozenSet<TipoCuenta> Activo = FrozenSet.Create(TipoCuenta.Activo);
    private static readonly FrozenSet<TipoCuenta> Pasivo = FrozenSet.Create(TipoCuenta.Pasivo);
    private static readonly FrozenSet<TipoCuenta> Gastos = FrozenSet.Create(TipoCuenta.Gastos);
    private static readonly FrozenSet<TipoCuenta> Ingresos = FrozenSet.Create(TipoCuenta.Ingresos);

    /// <summary>
    /// Tipo del plan SEPS que debe tener la cuenta asignada a este rol (uno solo por rol). Evita mapeos incoherentes.
    /// </summary>
    public static IReadOnlySet<TipoCuenta> TiposPermitidos(this RolContableAhorro rol) => rol switch
    {
        RolContableAhorro.ReferenciaFondos => Activo,
        RolContableAhorro.Control => Pasivo,
        RolContableAhorro.InteresSobreAhorros => Gastos,
        RolContableAhorro.InteresCausadoPorPagar => Pasivo,
        RolContableAhorro.IngresosPorCargos => Ingresos,
        RolContableAhorro.IngresosPorPenalidades => Ingresos,
        RolContableAhorro.TransferenciasEnSuspenso => Pasivo,
        RolContableAhorro.ControlSobregiro => Activo,
        RolContableAhorro.IngresosPorInteres => Ingresos,
        RolContableAhorro.PerdidasDadasDeBaja => Gastos,
        RolContableAhorro.PasivoPorEscheat => Pasivo,
        _ => throw new ArgumentOutOfRangeException(nameof(rol), rol, "Rol contable desconocido.")
    };
}
