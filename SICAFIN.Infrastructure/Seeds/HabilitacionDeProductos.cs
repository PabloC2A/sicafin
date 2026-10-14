using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Seeds;

/// <summary>
/// Un producto de ahorro, de crédito o de aporte activo debe tener los roles contables requeridos. Los productos de bases anteriores, que operaban
/// con cuentas de respaldo, quedan sin habilitar hasta que el contador les configure los roles y los habilite. Los que ya
/// tienen los roles completos siguen operando. Idempotente: no toca productos que ya están desactivados.
/// </summary>
internal static class HabilitacionDeProductos
{
    public const string Motivo = "Faltan los roles contables requeridos; configúrelos y habilite el producto.";

    public static async Task ReconciliarAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        await ReconciliarAhorroAsync(context, ct);
        await ReconciliarCreditoAsync(context, ct);
        await ReconciliarAporteAsync(context, ct);
    }

    private static async Task ReconciliarAhorroAsync(SicafinDbContext context, CancellationToken ct)
    {
        var activos = await context.ProductosAhorro.Where(p => p.Activo).ToListAsync(ct);
        if (activos.Count == 0)
            return;

        var ids = activos.Select(p => p.Id).ToList();
        var roles = (await context.MapeosRolProducto.AsNoTracking()
                .Where(m => ids.Contains(m.ProductoId) && m.MedioPagoId == MapeoRolProducto.CanalPorDefecto)
                .Select(m => new { m.ProductoId, m.Rol })
                .ToListAsync(ct))
            .GroupBy(m => m.ProductoId)
            .ToDictionary(g => g.Key, g => g.Select(m => m.Rol).ToHashSet());

        var cambiado = false;
        foreach (var producto in activos)
        {
            roles.TryGetValue(producto.Id, out var configurados);
            var completos = RolContableAhorroExtensiones.Requeridos(
                producto.Terminos.PermiteSobregiro, producto.Inactividad.SeguimientoActivo)
                .All(r => configurados?.Contains(r) == true);
            if (completos)
                continue;

            producto.Desactivar(Motivo, porFaltaDeRoles: true);
            cambiado = true;
        }

        if (cambiado)
            await context.SaveChangesAsync(ct);
    }

    private static async Task ReconciliarCreditoAsync(SicafinDbContext context, CancellationToken ct)
    {
        var activos = await context.ProductosCredito.Where(p => p.Activo).ToListAsync(ct);
        if (activos.Count == 0)
            return;

        var ids = activos.Select(p => p.Id).ToList();
        var roles = (await context.MapeosRolCredito.AsNoTracking()
                .Where(m => ids.Contains(m.ProductoCreditoId) && m.MedioPagoId == MapeoRolCredito.CanalPorDefecto)
                .Select(m => new { m.ProductoCreditoId, m.Rol })
                .ToListAsync(ct))
            .GroupBy(m => m.ProductoCreditoId)
            .ToDictionary(g => g.Key, g => g.Select(m => m.Rol).ToHashSet());

        var cambiado = false;
        foreach (var producto in activos)
        {
            roles.TryGetValue(producto.Id, out var configurados);
            if (RolContableCreditoExtensiones.Requeridos.All(r => configurados?.Contains(r) == true))
                continue;

            producto.Desactivar(Motivo, porFaltaDeRoles: true);
            cambiado = true;
        }

        if (cambiado)
            await context.SaveChangesAsync(ct);
    }

    private static async Task ReconciliarAporteAsync(SicafinDbContext context, CancellationToken ct)
    {
        var activos = await context.ProductosAporte.Where(p => p.Activo).ToListAsync(ct);
        if (activos.Count == 0)
            return;

        var ids = activos.Select(p => p.Id).ToList();
        var roles = (await context.MapeosRolAporte.AsNoTracking()
                .Where(m => ids.Contains(m.ProductoAporteId) && m.MedioPagoId == MapeoRolAporte.CanalPorDefecto)
                .Select(m => new { m.ProductoAporteId, m.Rol })
                .ToListAsync(ct))
            .GroupBy(m => m.ProductoAporteId)
            .ToDictionary(g => g.Key, g => g.Select(m => m.Rol).ToHashSet());

        var cambiado = false;
        foreach (var producto in activos)
        {
            roles.TryGetValue(producto.Id, out var configurados);
            if (RolContableAporteExtensiones.Requeridos.All(r => configurados?.Contains(r) == true))
                continue;

            producto.Desactivar(Motivo, porFaltaDeRoles: true);
            cambiado = true;
        }

        if (cambiado)
            await context.SaveChangesAsync(ct);
    }
}
