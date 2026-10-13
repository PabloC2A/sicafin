using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Resuelve la cuenta contable de un lado del asiento:
/// - actividad financiera: la cuenta global de la organización;
/// - rol del producto (de ahorro, de crédito o de aporte): la cuenta del producto. Solo la referencia de fondos tiene
///   cuenta por canal de pago, que tiene prioridad sobre la cuenta por defecto del producto; el resto de roles solo tiene
///   la cuenta por defecto.
/// Los roles no tienen respaldo: si el producto no tiene la cuenta del rol, la operación se rechaza. Sin cuenta configurada
/// no hay asiento y sin asiento no hay movimiento.
/// </summary>
internal static class ResolvedorCuentaContable
{
    /// <summary>
    /// Cuenta de un rol de ahorro del producto. Para la referencia de fondos, la del canal de pago si la hay; si no, la del
    /// producto por defecto. Sin ninguna, la operación se rechaza y el mensaje nombra el rol que falta.
    /// </summary>
    public static async Task<Resultado<string>> ResolverRolAhorroAsync(
        IMapeoRolProductoRepositorio roles, Guid productoId, RolContableAhorro rol, Guid medioPagoId, CancellationToken ct)
    {
        if (await BuscarRolAsync(roles, productoId, rol, medioPagoId, ct) is { } cuenta)
            return cuenta;

        var nombre = await roles.NombreDelProductoAsync(productoId, ct);
        return DomainError.BusinessRule(
            $"El producto{Producto(nombre)} no tiene cuenta contable para el rol «{rol.Nombre()}». " +
            "Configúrela en el producto antes de operar.");
    }

    /// <summary>« «Nombre»» para insertar tras «El producto», o nada si no se conoce el nombre.</summary>
    private static string Producto(string? nombre) =>
        string.IsNullOrWhiteSpace(nombre) ? string.Empty : $" «{nombre.Trim()}»";

    /// <summary>
    /// Cuenta de un rol de crédito del producto. Para los fondos, la del canal de pago si la hay; si no, la del producto
    /// por defecto. Sin ninguna, la operación se rechaza y el mensaje nombra el rol que falta.
    /// </summary>
    public static async Task<Resultado<string>> ResolverRolCreditoAsync(
        IMapeoRolCreditoRepositorio roles, Guid productoCreditoId, RolContableCredito rol, Guid medioPagoId,
        CancellationToken ct)
    {
        if (rol == RolContableCredito.ReferenciaFondos && medioPagoId != MapeoRolCredito.CanalPorDefecto
            && await roles.ObtenerAsync(productoCreditoId, rol, medioPagoId, ct) is { } porCanal)
            return porCanal.CuentaCodigo;

        var porDefecto = await roles.ObtenerAsync(productoCreditoId, rol, MapeoRolCredito.CanalPorDefecto, ct);
        if (porDefecto is not null)
            return porDefecto.CuentaCodigo;

        var nombre = await roles.NombreDelProductoAsync(productoCreditoId, ct);
        return DomainError.BusinessRule(
            $"El producto de crédito{Producto(nombre)} no tiene cuenta contable para el rol «{rol.Nombre()}». " +
            "Configúrela en el producto antes de operar.");
    }

    /// <summary>
    /// Cuenta de un rol de aporte del producto. Para los fondos, la del canal de pago si la hay; si no, la del producto por
    /// defecto. Sin ninguna, la operación se rechaza y el mensaje nombra el rol que falta.
    /// </summary>
    public static async Task<Resultado<string>> ResolverRolAporteAsync(
        IMapeoRolAporteRepositorio roles, Guid productoAporteId, RolContableAporte rol, Guid medioPagoId,
        CancellationToken ct)
    {
        if (rol == RolContableAporte.ReferenciaFondos && medioPagoId != MapeoRolAporte.CanalPorDefecto
            && await roles.ObtenerAsync(productoAporteId, rol, medioPagoId, ct) is { } porCanal)
            return porCanal.CuentaCodigo;

        var porDefecto = await roles.ObtenerAsync(productoAporteId, rol, MapeoRolAporte.CanalPorDefecto, ct);
        if (porDefecto is not null)
            return porDefecto.CuentaCodigo;

        var nombre = await roles.NombreDelProductoAsync(productoAporteId, ct);
        return DomainError.BusinessRule(
            $"El producto de aporte{Producto(nombre)} no tiene cuenta contable para el rol «{rol.Nombre()}». " +
            "Configúrela en el producto antes de operar.");
    }

    /// <summary>Cuenta global de una actividad financiera; si no está configurada, rechaza nombrando la actividad.</summary>
    public static async Task<Resultado<string>> ResolverActividadAsync(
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
