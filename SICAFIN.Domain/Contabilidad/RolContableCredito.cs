using System.Collections.Frozen;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Roles contables de los créditos. El producto de crédito asigna una cuenta real
/// del plan a cada rol; las operaciones de cartera se asientan por rol, no por código de operación.
/// </summary>
public enum RolContableCredito
{
    /// <summary>Fondos de caja o banco: crédito del desembolso y débito de los cobros. Admite canal de pago.</summary>
    ReferenciaFondos = 1,

    /// <summary>Cartera de créditos: lo desembolsado y aún no cobrado (capital).</summary>
    CarteraDeCreditos = 2,

    /// <summary>Ingreso por el interés cobrado de la cartera.</summary>
    InteresSobreCreditos = 3,

    /// <summary>Ingreso por el interés de mora cobrado.</summary>
    InteresDeMora = 4,

    /// <summary>Ingreso por los cargos de crédito cobrados (comisiones, seguros, gastos).</summary>
    IngresosPorComisiones = 5,

    /// <summary>Pasivo por lo que el socio pagó de más y se le debe.</summary>
    SobrepagoAFavorDelSocio = 6,

    /// <summary>Gasto por la provisión de cartera.</summary>
    GastoPorProvision = 7,

    /// <summary>Provisión acumulada de cartera: cuenta regularizadora del activo.</summary>
    ProvisionAcumulada = 8
}

public static class RolContableCreditoExtensiones
{
    /// <summary>
    /// Roles que un producto de crédito debe tener para habilitarse: los que usan sus flujos (desembolso, cobro, reverso,
    /// devolución del valor a favor y provisión diaria).
    /// </summary>
    public static IReadOnlyList<RolContableCredito> Requeridos { get; } = Enum.GetValues<RolContableCredito>();

    /// <summary>Nombre del rol para quien configura el producto y para los mensajes de error.</summary>
    public static string Nombre(this RolContableCredito rol) => rol switch
    {
        RolContableCredito.ReferenciaFondos => "fondos de crédito (caja o bancos)",
        RolContableCredito.CarteraDeCreditos => "cartera de créditos",
        RolContableCredito.InteresSobreCreditos => "intereses sobre créditos",
        RolContableCredito.InteresDeMora => "intereses de mora",
        RolContableCredito.IngresosPorComisiones => "ingresos por cargos de crédito",
        RolContableCredito.SobrepagoAFavorDelSocio => "valores a favor del socio",
        RolContableCredito.GastoPorProvision => "gasto por provisión de cartera",
        RolContableCredito.ProvisionAcumulada => "provisión acumulada de cartera",
        _ => rol.ToString()
    };

    private static readonly FrozenSet<TipoCuenta> Activo = FrozenSet.Create(TipoCuenta.Activo);
    private static readonly FrozenSet<TipoCuenta> Pasivo = FrozenSet.Create(TipoCuenta.Pasivo);
    private static readonly FrozenSet<TipoCuenta> Gastos = FrozenSet.Create(TipoCuenta.Gastos);
    private static readonly FrozenSet<TipoCuenta> Ingresos = FrozenSet.Create(TipoCuenta.Ingresos);

    /// <summary>Tipo del plan SEPS que debe tener la cuenta asignada a este rol. Evita mapeos incoherentes.</summary>
    public static IReadOnlySet<TipoCuenta> TiposPermitidos(this RolContableCredito rol) => rol switch
    {
        RolContableCredito.ReferenciaFondos => Activo,
        RolContableCredito.CarteraDeCreditos => Activo,
        RolContableCredito.InteresSobreCreditos => Ingresos,
        RolContableCredito.InteresDeMora => Ingresos,
        RolContableCredito.IngresosPorComisiones => Ingresos,
        RolContableCredito.SobrepagoAFavorDelSocio => Pasivo,
        RolContableCredito.GastoPorProvision => Gastos,
        RolContableCredito.ProvisionAcumulada => Activo,
        _ => throw new ArgumentOutOfRangeException(nameof(rol), rol, "Rol contable desconocido.")
    };
}
