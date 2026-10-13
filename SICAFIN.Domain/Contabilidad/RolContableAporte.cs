using System.Collections.Frozen;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Roles contables de los certificados de aportación: referencia de fondos y capital. El producto de aporte asigna una cuenta real del plan a cada rol; las operaciones se
/// asientan por rol, no por código de operación. Los excedentes no son del producto: se reparten entre todas las cuentas y
/// usan actividades financieras de la organización.
/// </summary>
public enum RolContableAporte
{
    /// <summary>Fondos de caja o banco: débito de la compra y crédito de la devolución. Admite canal de pago.</summary>
    ReferenciaFondos = 1,

    /// <summary>Capital social: aportes de los socios (patrimonio). Se acredita con la compra y se debita al devolver.</summary>
    CapitalSocial = 2
}

public static class RolContableAporteExtensiones
{
    /// <summary>Roles que un producto de aporte debe tener para habilitarse: los que usan sus flujos.</summary>
    public static IReadOnlyList<RolContableAporte> Requeridos { get; } = Enum.GetValues<RolContableAporte>();

    /// <summary>Nombre del rol para quien configura el producto y para los mensajes de error.</summary>
    public static string Nombre(this RolContableAporte rol) => rol switch
    {
        RolContableAporte.ReferenciaFondos => "fondos de aportes (caja o bancos)",
        RolContableAporte.CapitalSocial => "capital social (aportes de socios)",
        _ => rol.ToString()
    };

    private static readonly FrozenSet<TipoCuenta> Activo = FrozenSet.Create(TipoCuenta.Activo);
    private static readonly FrozenSet<TipoCuenta> Patrimonio = FrozenSet.Create(TipoCuenta.Patrimonio);

    /// <summary>Tipo del plan SEPS que debe tener la cuenta asignada a este rol. Evita mapeos incoherentes.</summary>
    public static IReadOnlySet<TipoCuenta> TiposPermitidos(this RolContableAporte rol) => rol switch
    {
        RolContableAporte.ReferenciaFondos => Activo,
        RolContableAporte.CapitalSocial => Patrimonio,
        _ => throw new ArgumentOutOfRangeException(nameof(rol), rol, "Rol contable desconocido.")
    };
}
