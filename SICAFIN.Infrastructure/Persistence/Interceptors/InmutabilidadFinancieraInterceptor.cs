using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Interceptor de persistencia que garantiza la inmutabilidad de operaciones financieras:
/// asientos contables publicados, renglones de libreta de ahorro, transacciones de crédito
/// y abonos a cargos confirmados no pueden ser modificados (UPDATE) ni eliminados (DELETE).
/// Toda corrección se realiza exclusivamente mediante reversos y transacciones compensatorias.
/// </summary>
public sealed class InmutabilidadFinancieraInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ValidarInmutabilidadFinanciera(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ValidarInmutabilidadFinanciera(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void ValidarInmutabilidadFinanciera(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AsientoContable asiento)
            {
                ValidarAsientoContable(entry, asiento);
                continue;
            }

            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                ValidarEntidadInmutable(entry.Entity);
            }
        }
    }

    private static void ValidarAsientoContable(EntityEntry entry, AsientoContable asiento)
    {
        var estadoOriginal = LeerEstadoOriginalAsiento(entry);
        if (estadoOriginal != EstadoAsiento.Publicado)
            return;

        if (entry.State == EntityState.Deleted)
        {
            throw new InvalidOperationException(
                $"Violación de Inmutabilidad Financiera: El asiento contable publicado {asiento.Numero} ('{asiento.Detalle}') no puede ser eliminado.");
        }

        if (entry.State != EntityState.Modified)
            return;

        var soloModificoReverso = entry.Properties
            .Where(p => p.IsModified)
            .All(p => p.Metadata.Name is nameof(AsientoContable.EsReversado)
                or nameof(AsientoContable.AsientoReversoId)
                or nameof(asiento.ModificadoEn)
                or nameof(asiento.ModificadoPor));

        if (!soloModificoReverso)
        {
            throw new InvalidOperationException(
                $"Violación de Inmutabilidad Financiera: El asiento contable publicado {asiento.Numero} ('{asiento.Detalle}') es inmutable y no puede ser modificado; use un asiento de reverso.");
        }
    }

    private static void ValidarEntidadInmutable(object entidad)
    {
        var mensaje = entidad switch
        {
            Partida => "Violación de Inmutabilidad Financiera: Las partidas contables no pueden ser modificadas ni eliminadas directamente.",
            MovimientoAhorro => "Violación de Inmutabilidad Financiera: Los movimientos de ahorro confirmados no pueden ser modificados ni eliminados.",
            TransaccionCredito => "Violación de Inmutabilidad Financiera: Las transacciones de crédito confirmadas no pueden ser modificadas ni eliminadas; use una reversión.",
            AbonoCargo or AbonoCargoCuenta => "Violación de Inmutabilidad Financiera: Los abonos a cargos confirmados no pueden ser modificados ni eliminados.",
            MovimientoCaja => "Violación de Inmutabilidad Financiera: Los movimientos de caja confirmados no pueden ser modificados ni eliminados.",
            MovimientoAporte => "Violación de Inmutabilidad Financiera: Los movimientos de aportes confirmados no pueden ser modificados ni eliminados.",
            AuditoriaComando => "Violación de Inmutabilidad Financiera: Los registros de auditoría son estrictamente inmutables.",
            _ => null
        };

        if (mensaje is not null)
        {
            throw new InvalidOperationException(mensaje);
        }
    }

    private static EstadoAsiento? LeerEstadoOriginalAsiento(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
            return null;

        var estadoOriginalRaw = entry.OriginalValues[nameof(AsientoContable.Estado)];
        return estadoOriginalRaw switch
        {
            EstadoAsiento e => e,
            string s when Enum.TryParse<EstadoAsiento>(s, out var parsed) => parsed,
            _ => null
        };
    }
}
