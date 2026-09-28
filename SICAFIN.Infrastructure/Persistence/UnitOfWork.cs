using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Common;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class UnitOfWork(SicafinDbContext context, IMediator mediator) : IUnitOfWork
{
    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        var resultado = await context.SaveChangesAsync(cancellationToken);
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
                await mediator.Publish(new NotificacionDominio<IDominioEvento>(evento), ct);

            agregado.LimpiarEventos();
        }
    }
}
