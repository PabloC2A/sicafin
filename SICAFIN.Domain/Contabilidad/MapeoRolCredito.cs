using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Cuenta contable que un producto de crédito asigna a un rol. Para <see cref="RolContableCredito.ReferenciaFondos"/> puede haber una cuenta por canal de pago;
/// <see cref="CanalPorDefecto"/> identifica la cuenta general del producto.
/// </summary>
public sealed class MapeoRolCredito : EntidadBase
{
    /// <summary>Sin canal de pago: cuenta por defecto del rol para el producto.</summary>
    public static readonly Guid CanalPorDefecto = Guid.Empty;

    public Guid ProductoCreditoId { get; private set; }
    public RolContableCredito Rol { get; private set; }
    public Guid MedioPagoId { get; private set; }
    public string CuentaCodigo { get; private set; } = null!;

    private MapeoRolCredito() { }

    public static MapeoRolCredito Crear(
        Guid productoCreditoId, RolContableCredito rol, string cuentaCodigo, Guid? medioPagoId = null)
    {
        if (productoCreditoId == Guid.Empty)
            throw new DomainException("El producto de crédito es obligatorio para el mapeo contable.");

        if (!Enum.IsDefined(rol))
            throw new DomainException($"El rol contable '{rol}' no es válido.");

        var canal = medioPagoId ?? CanalPorDefecto;
        if (canal != CanalPorDefecto && rol != RolContableCredito.ReferenciaFondos)
            throw new DomainException("Solo los fondos del crédito admiten canal de pago.");

        return new MapeoRolCredito
        {
            ProductoCreditoId = productoCreditoId,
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
