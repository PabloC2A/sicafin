using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Interceptor de persistencia que impone de forma estricta el principio contable
/// de partida doble (Débitos = Créditos) antes de guardar cualquier asiento contable publicado.
/// </summary>
public sealed class IntegridadContableInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ValidarIntegridadContable(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ValidarIntegridadContable(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void ValidarIntegridadContable(DbContext? context)
    {
        if (context is null)
            return;

        var entries = context.ChangeTracker.Entries<AsientoContable>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified);

        foreach (var entry in entries)
        {
            var asiento = entry.Entity;
            if (asiento.Estado == EstadoAsiento.Publicado)
            {
                if (!asiento.EstaBalanceado)
                {
                    throw new InvalidOperationException(
                        $"Violación de Integridad Contable: El asiento {asiento.Numero} ('{asiento.Detalle}') está publicado pero no balancea antes de persistir. " +
                        $"Total Debe: {asiento.TotalDebe:N2}, Total Haber: {asiento.TotalHaber:N2}.");
                }

                if (!asiento.Partidas.Any(p => p.Debe > 0) || !asiento.Partidas.Any(p => p.Haber > 0))
                {
                    throw new InvalidOperationException(
                        $"Violación de Integridad Contable: El asiento {asiento.Numero} ('{asiento.Detalle}') debe tener al menos una partida al debe y una al haber.");
                }
            }
        }
    }
}
