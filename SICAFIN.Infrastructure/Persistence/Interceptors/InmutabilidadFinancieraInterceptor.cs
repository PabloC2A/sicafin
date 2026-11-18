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
            // 1. Asientos Contables Publicados
            if (entry.Entity is AsientoContable asiento)
            {
                var estadoOriginal = LeerEstadoOriginalAsiento(entry);
                if (entry.State == EntityState.Deleted && estadoOriginal == EstadoAsiento.Publicado)
                {
                    throw new InvalidOperationException(
                        $"Violación de Inmutabilidad Financiera: El asiento contable publicado {asiento.Numero} ('{asiento.Detalle}') no puede ser eliminado.");
                }

                if (entry.State == EntityState.Modified && estadoOriginal == EstadoAsiento.Publicado)
                {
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
            }

            // 2. Partidas Contables
            if (entry.Entity is Partida && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Las partidas contables no pueden ser modificadas ni eliminadas directamente.");
            }

            // 3. Movimientos de Ahorro
            if (entry.Entity is MovimientoAhorro && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Los movimientos de ahorro confirmados no pueden ser modificados ni eliminados.");
            }

            // 4. Transacciones de Crédito
            if (entry.Entity is TransaccionCredito && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Las transacciones de crédito confirmadas no pueden ser modificadas ni eliminadas; use una reversión.");
            }

            // 5. Abonos a Cargos (clientes y ahorro)
            if (entry.Entity is AbonoCargo or AbonoCargoCuenta && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Los abonos a cargos confirmados no pueden ser modificados ni eliminados.");
            }

            // 6. Movimientos de Caja
            if (entry.Entity is MovimientoCaja && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Los movimientos de caja confirmados no pueden ser modificados ni eliminados.");
            }

            // 7. Movimientos de Aportes
            if (entry.Entity is MovimientoAporte && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Los movimientos de aportes confirmados no pueden ser modificados ni eliminados.");
            }

            // 8. Bitácora de Auditoría
            if (entry.Entity is AuditoriaComando && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Violación de Inmutabilidad Financiera: Los registros de auditoría son estrictamente inmutables.");
            }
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
