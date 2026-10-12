using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Resuelve la cuenta contable de un lado del asiento:
/// - actividad financiera: la cuenta global de la organización;
/// - rol del producto: la cuenta del producto. Solo la referencia de fondos tiene cuenta por canal de pago, que tiene
///   prioridad sobre la cuenta por defecto del producto; el resto de roles solo tiene la cuenta por defecto.
/// Para los renglones de ahorro, un rol que el producto no tiene cae al lado equivalente de la operación global (DEAH,
/// REAH, INAH, NDAH, RTAH). Si ninguno lo tiene, la operación se rechaza con un motivo claro: sin asiento no hay movimiento.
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
            return await DeRolAsync(roles, productoId, rol, medioPagoId, ct);

        throw new ArgumentException("El lado contable no indica ni un rol ni una actividad financiera.", nameof(lado));
    }

    /// <summary>
    /// Cuenta de un lado de un renglón de ahorro: el rol del producto y, si falta, el lado de la operación global indicada
    /// (<paramref name="operacionRespaldo"/>). El control de sobregiro no pasa operación de respaldo: no existe en la
    /// operación global, así que sin su cuenta el renglón se rechaza.
    /// </summary>
    public static async Task<Resultado<string>> ResolverConRespaldoAsync(
        IMapeoRolProductoRepositorio roles,
        IMapeoContableRepositorio mapeos,
        Guid productoId,
        RolContableAhorro rol,
        Guid medioPagoId,
        string? operacionRespaldo,
        bool ladoDebe,
        CancellationToken ct)
    {
        if (await BuscarRolAsync(roles, productoId, rol, medioPagoId, ct) is { } cuenta)
            return cuenta;

        if (operacionRespaldo is not null &&
            await mapeos.ObtenerAsync(operacionRespaldo, productoId, ct) is { } mapeo)
            return ladoDebe ? mapeo.CuentaDebeCodigo : mapeo.CuentaHaberCodigo;

        return DomainError.BusinessRule(
            $"El producto no tiene cuenta para el rol '{rol}' y no hay respaldo global. Configúrela antes de operar.");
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

    private static async Task<Resultado<string>> DeRolAsync(
        IMapeoRolProductoRepositorio roles, Guid productoId, RolContableAhorro rol, Guid medioPagoId, CancellationToken ct)
    {
        if (await BuscarRolAsync(roles, productoId, rol, medioPagoId, ct) is { } cuenta)
            return cuenta;

        return DomainError.BusinessRule(
            $"El producto no tiene cuenta para el rol '{rol}'. Configúrela antes de operar.");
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
