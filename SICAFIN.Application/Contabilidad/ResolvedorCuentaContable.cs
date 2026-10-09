using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Resuelve la cuenta contable de un lado del asiento (equiv. getLinkedGLAccountForSavingsProduct de Fineract):
/// - actividad financiera: la cuenta global de la organización;
/// - rol del producto: la cuenta del producto. Solo la referencia de fondos tiene cuenta por canal de pago, que
///   tiene prioridad sobre la cuenta por defecto del producto; el resto de roles solo tiene la cuenta por defecto.
/// Fineract falla con un error de puntero nulo si falta la cuenta; aquí se rechaza la operación con un motivo claro.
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
        if (rol == RolContableAhorro.ReferenciaFondos && medioPagoId != MapeoRolProducto.CanalPorDefecto)
        {
            var porCanal = await roles.ObtenerAsync(productoId, rol, medioPagoId, ct);
            if (porCanal is not null)
                return porCanal.CuentaCodigo;
        }

        var porDefecto = await roles.ObtenerAsync(productoId, rol, MapeoRolProducto.CanalPorDefecto, ct);
        if (porDefecto is not null)
            return porDefecto.CuentaCodigo;

        return DomainError.BusinessRule(
            $"El producto no tiene cuenta para el rol '{rol}'. Configúrela antes de operar.");
    }
}
