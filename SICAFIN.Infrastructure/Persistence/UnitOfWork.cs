using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Common;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class UnitOfWork : IUnitOfWork
{
    private readonly SicafinDbContext _context;
    private readonly IMediator _mediator;

    public UnitOfWork(SicafinDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        var resultado = await _context.SaveChangesAsync(cancellationToken);
        await PublicarEventosAsync(cancellationToken);
        return resultado;
    }

    private async Task PublicarEventosAsync(CancellationToken ct)
    {
        var agregados = _context.ChangeTracker
            .Entries<AgregadoRaiz>()
            .Select(e => e.Entity)
            .Where(a => a.Eventos.Count > 0)
            .ToList();

        foreach (var agregado in agregados)
        {
            foreach (var evento in agregado.Eventos)
                await _mediator.Publish(new NotificacionDominio<IDominioEvento>(evento), ct);

            agregado.LimpiarEventos();
        }
    }
}
