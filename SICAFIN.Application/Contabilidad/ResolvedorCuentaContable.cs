using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Resuelve la cuenta contable de un lado del asiento:
/// - actividad financiera: la cuenta global de la organización;
/// - rol del producto: la cuenta del producto. Solo la referencia de fondos tiene cuenta por canal de pago, que tiene
///   prioridad sobre la cuenta por defecto del producto; el resto de roles solo tiene la cuenta por defecto.
/// Los roles de ahorro no tienen respaldo: si el producto no tiene la cuenta del rol, la operación se rechaza. Sin cuenta
/// configurada no hay asiento y sin asiento no hay movimiento.
/// </summary>
internal static class ResolvedorCuentaContable
{
    public static async Task<Resultado<string>> ResolverAsync(
        IMapeoRolProductoRepositorio roles,
        IMapeoActividadFinancieraRepositorio actividades,
        Guid productoId,
        LadoContable lado,
        Guid medioPagoId,
        CancellationToken ct)
    {
        if (lado.Actividad is { } actividad)
            return await DeActividadAsync(actividades, actividad, ct);

        if (lado.Rol is { } rol)
            return await ResolverRolAhorroAsync(roles, productoId, rol, medioPagoId, ct);

        throw new ArgumentException("El lado contable no indica ni un rol ni una actividad financiera.", nameof(lado));
    }

    /// <summary>
    /// Cuenta de un rol de ahorro del producto. Para la referencia de fondos, la del canal de pago si la hay; si no, la del
    /// producto por defecto. Sin ninguna, la operación se rechaza y el mensaje nombra el rol que falta.
    /// </summary>
    public static async Task<Resultado<string>> ResolverRolAhorroAsync(
        IMapeoRolProductoRepositorio roles, Guid productoId, RolContableAhorro rol, Guid medioPagoId, CancellationToken ct)
    {
        if (await BuscarRolAsync(roles, productoId, rol, medioPagoId, ct) is { } cuenta)
            return cuenta;

        return DomainError.BusinessRule(
            $"El producto no tiene cuenta contable para el rol «{rol.Nombre()}». Configúrela en el producto antes de operar.");
    }

    private static async Task<Resultado<string>> DeActividadAsync(
        IMapeoActividadFinancieraRepositorio actividades, ActividadFinanciera actividad, CancellationToken ct)
    {
        var mapeo = await actividades.ObtenerAsync(actividad, ct);
        if (mapeo is null)
            return DomainError.BusinessRule(
                $"No hay cuenta para la actividad financiera '{actividad}'. Configúrela antes de operar.");

        return mapeo.CuentaCodigo;
    }

    /// <summary>La cuenta del rol para el canal de pago si el rol lo admite y el producto la tiene; si no, la del canal por defecto.</summary>
    private static async Task<string?> BuscarRolAsync(
        IMapeoRolProductoRepositorio roles, Guid productoId, RolContableAhorro rol, Guid medioPagoId, CancellationToken ct)
    {
        if (rol == RolContableAhorro.ReferenciaFondos && medioPagoId != MapeoRolProducto.CanalPorDefecto)
        {
            var porCanal = await roles.ObtenerAsync(productoId, rol, medioPagoId, ct);
            if (porCanal is not null)
                return porCanal.CuentaCodigo;
        }

        var porDefecto = await roles.ObtenerAsync(productoId, rol, MapeoRolProducto.CanalPorDefecto, ct);
        return porDefecto?.CuentaCodigo;
    }
}
