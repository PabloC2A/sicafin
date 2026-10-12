using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Seeds;

/// <summary>
/// Período contable del mes en curso. Es la única semilla contable: el plan de cuentas, los mapeos por operación y por rol,
/// las actividades financieras y las cuentas de los impuestos no tienen valores por defecto. Los configura el contador en
/// cada instalación, como en Fineract. Idempotente.
/// </summary>
internal static class SeedPeriodoContable
{
    public static async Task AsegurarPeriodoActualAsync(SicafinDbContext context, CancellationToken ct = default)
    {
        // Hora local, como la fecha operativa del sistema: con UTC, pasadas las 19:00 del último día del mes se
        // aseguraría el período del mes siguiente y las operaciones de esa tarde quedarían sin período.
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var existe = await context.PeriodosContables
            .AnyAsync(p => p.Anio == hoy.Year && p.Mes == hoy.Month, ct);

        if (!existe)
        {
            await context.PeriodosContables.AddAsync(PeriodoContable.Crear(hoy.Year, hoy.Month), ct);
            await context.SaveChangesAsync(ct);
        }
    }
}
