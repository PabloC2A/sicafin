using MediatR;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class UnitOfWork(SicafinDbContext context, IMediator mediator) : IUnitOfWork
{
    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        int resultado;
        try
        {
            resultado = await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entrada => entrada.Entity is Credito))
        {
            throw new ConflictoConcurrenciaCreditoException(ex);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entrada => entrada.Entity is TurnoCaja))
        {
            throw new ConflictoConcurrenciaTurnoException(ex);
        }
        await PublicarEventosAsync(cancellationToken);
        return resultado;
    }

    public void DescartarCambios() => context.ChangeTracker.Clear();

    private async Task PublicarEventosAsync(CancellationToken ct)
    {
        var agregados = context.ChangeTracker
            .Entries<AgregadoRaiz>()
            .Select(e => e.Entity)
            .Where(a => a.Eventos.Count > 0)
            .ToList();

        foreach (var agregado in agregados)
        {
            foreach (var evento in agregado.Eventos)
                await mediator.Publish(NotificacionesDominio.ParaEvento(evento), ct);

            agregado.LimpiarEventos();
        }
    }
}
