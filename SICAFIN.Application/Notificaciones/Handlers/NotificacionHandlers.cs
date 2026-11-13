using SICAFIN.Application.Common;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Application.Notificaciones.Handlers;

internal sealed class MarcarNotificacionLeidaHandler(INotificacionRepositorio buzon, IUnitOfWork uow)
    : IManejadorComando<MarcarNotificacionLeida, Guid>
{
    public async Task<Resultado<Guid>> Handle(MarcarNotificacionLeida c, CancellationToken ct)
    {
        var n = await buzon.ObtenerPorIdAsync(c.NotificacionId, ct);
        if (n is null) return DomainError.NotFound("Notificación", c.NotificacionId);
        n.MarcarLeida();
        n.EstablecerModificadoPor(c.UsuarioId.Trim());
        buzon.Actualizar(n);
        await uow.GuardarCambiosAsync(ct);
        return n.Id;
    }
}

internal sealed class ListarPendientesHandler(INotificacionRepositorio buzon)
    : IManejadorConsulta<ListarPendientes, IReadOnlyList<NotificacionDto>>
{
    public async Task<Resultado<IReadOnlyList<NotificacionDto>>> Handle(ListarPendientes q, CancellationToken ct)
    {
        var lista = await buzon.ListarPendientesAsync(q.SucursalId, ct);
        IReadOnlyList<NotificacionDto> dtos = lista
            .Select(n => new NotificacionDto(n.Id, n.Tipo.ToString(), n.Mensaje, n.Fecha, n.ReferenciaId, n.SucursalId))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<NotificacionDto>>.Exitoso(dtos);
    }
}
