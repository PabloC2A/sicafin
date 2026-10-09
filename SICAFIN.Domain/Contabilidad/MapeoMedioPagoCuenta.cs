using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Amarre medio de cobro/pago → cuenta contable (equiv. PaymentTypeToGLAccountMapper
/// de Fineract, simplificado): el efectivo cuadra contra ventanilla, la
/// transferencia/cheque contra bancos. Sin system_defined: todo gestionable.
/// </summary>
/// <remarks>
/// Reemplazado en la fase 1 por <see cref="MapeoRolProducto"/> (canal de pago → cuenta de fondos por producto).
/// Ningún flujo de contabilización lo consulta. Se retira cuando el Desktop deje de usar
/// <c>CrearMapeoMedioPago</c>; ver <c>docs/desktop-pendientes-fase1.md</c>.
/// </remarks>
public sealed class MapeoMedioPagoCuenta : EntidadBase
{
    public Guid MedioPagoId { get; private set; }
    public string CuentaCodigo { get; private set; } = null!;

    private MapeoMedioPagoCuenta() { }

    public static MapeoMedioPagoCuenta Crear(Guid medioPagoId, string cuentaCodigo)
    {
        if (medioPagoId == Guid.Empty)
            throw new DomainException("El medio de pago es obligatorio.");
        if (!CuentaContable.EsCodigoValido(cuentaCodigo))
            throw new DomainException($"La cuenta '{cuentaCodigo}' no es válida.");

        return new MapeoMedioPagoCuenta
        {
            MedioPagoId = medioPagoId,
            CuentaCodigo = CuentaContable.Normalizar(cuentaCodigo)
        };
    }
}
