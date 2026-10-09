using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Cuenta contable que un producto asigna a un rol (equiv. ProductToGLAccountMapping de Fineract).
/// Para <see cref="RolContableAhorro.ReferenciaFondos"/> puede haber una cuenta por canal de pago;
/// <see cref="CanalPorDefecto"/> identifica la cuenta general del producto.
/// </summary>
public sealed class MapeoRolProducto : EntidadBase
{
    /// <summary>Sin canal de pago: cuenta por defecto del rol para el producto.</summary>
    public static readonly Guid CanalPorDefecto = Guid.Empty;

    public Guid ProductoId { get; private set; }
    public RolContableAhorro Rol { get; private set; }
    public Guid MedioPagoId { get; private set; }
    public string CuentaCodigo { get; private set; } = null!;

    private MapeoRolProducto() { }

    public static MapeoRolProducto Crear(Guid productoId, RolContableAhorro rol, string cuentaCodigo, Guid? medioPagoId = null)
    {
        if (productoId == Guid.Empty)
            throw new DomainException("El producto es obligatorio para el mapeo contable.");

        if (!Enum.IsDefined(rol))
            throw new DomainException($"El rol contable '{rol}' no es válido.");

        var canal = medioPagoId ?? CanalPorDefecto;
        if (canal != CanalPorDefecto && rol != RolContableAhorro.ReferenciaFondos)
            throw new DomainException("Solo la referencia de fondos admite canal de pago.");

        return new MapeoRolProducto
        {
            ProductoId = productoId,
            Rol = rol,
            MedioPagoId = canal,
            CuentaCodigo = NormalizarCuenta(cuentaCodigo)
        };
    }

    /// <summary>
    /// Cambia la cuenta del rol. Solo afecta a operaciones futuras: los asientos ya publicados conservan
    /// las cuentas con que se registraron.
    /// </summary>
    public void CambiarCuenta(string cuentaCodigo) => CuentaCodigo = NormalizarCuenta(cuentaCodigo);

    private static string NormalizarCuenta(string cuentaCodigo)
    {
        if (!CuentaContable.EsCodigoValido(cuentaCodigo))
            throw new DomainException($"La cuenta '{cuentaCodigo}' no es válida.");

        return CuentaContable.Normalizar(cuentaCodigo);
    }
}
