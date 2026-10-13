using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Amarre medio de cobro/pago → cuenta contable: el efectivo cuadra contra ventanilla, la
/// transferencia/cheque contra bancos. Todo es gestionable.
/// </summary>
/// <remarks>
/// Reemplazado por los roles de fondos de cada producto (<see cref="MapeoRolProducto"/>, <see cref="MapeoRolCredito"/>, <see cref="MapeoRolAporte"/>), que eligen la cuenta por canal de pago.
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
