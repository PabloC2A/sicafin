using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Cuenta contable que un producto de aporte asigna a un rol. Para <see cref="RolContableAporte.ReferenciaFondos"/> puede
/// haber una cuenta por canal de pago; <see cref="CanalPorDefecto"/> identifica la cuenta general del producto.
/// </summary>
public sealed class MapeoRolAporte : EntidadBase
{
    /// <summary>Sin canal de pago: cuenta por defecto del rol para el producto.</summary>
    public static readonly Guid CanalPorDefecto = Guid.Empty;

    public Guid ProductoAporteId { get; private set; }
    public RolContableAporte Rol { get; private set; }
    public Guid MedioPagoId { get; private set; }
    public string CuentaCodigo { get; private set; } = null!;

    private MapeoRolAporte() { }

    public static MapeoRolAporte Crear(
        Guid productoAporteId, RolContableAporte rol, string cuentaCodigo, Guid? medioPagoId = null)
    {
        if (productoAporteId == Guid.Empty)
            throw new DomainException("El producto de aporte es obligatorio para el mapeo contable.");

        if (!Enum.IsDefined(rol))
            throw new DomainException($"El rol contable '{rol}' no es válido.");

        var canal = medioPagoId ?? CanalPorDefecto;
        if (canal != CanalPorDefecto && rol != RolContableAporte.ReferenciaFondos)
            throw new DomainException("Solo los fondos del aporte admiten canal de pago.");

        return new MapeoRolAporte
        {
            ProductoAporteId = productoAporteId,
            Rol = rol,
            MedioPagoId = canal,
            CuentaCodigo = NormalizarCuenta(cuentaCodigo)
        };
    }

    /// <summary>
    /// Cambia la cuenta del rol. Solo afecta a operaciones futuras: los asientos ya publicados conservan las cuentas con
    /// que se registraron.
    /// </summary>
    public void CambiarCuenta(string cuentaCodigo) => CuentaCodigo = NormalizarCuenta(cuentaCodigo);

    private static string NormalizarCuenta(string cuentaCodigo)
    {
        if (!CuentaContable.EsCodigoValido(cuentaCodigo))
            throw new DomainException($"La cuenta '{cuentaCodigo}' no es válida.");

        return CuentaContable.Normalizar(cuentaCodigo);
    }
}
