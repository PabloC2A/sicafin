using SICAFIN.Application.Common;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Application.Notificaciones.Handlers;

internal sealed class MarcarNotificacionLeidaHandler : IManejadorComando<MarcarNotificacionLeida, Guid>
{
    private readonly INotificacionRepositorio _buzon;
    private readonly IUnitOfWork _uow;
    public MarcarNotificacionLeidaHandler(INotificacionRepositorio buzon, IUnitOfWork uow) { _buzon = buzon; _uow = uow; }

    public async Task<Resultado<Guid>> Handle(MarcarNotificacionLeida c, CancellationToken ct)
    {
        var n = await _buzon.ObtenerPorIdAsync(c.NotificacionId, ct);
        if (n is null) return DomainError.NotFound("Notificación", c.NotificacionId);
        n.MarcarLeida();
        n.EstablecerModificadoPor(c.UsuarioId.Trim());
        _buzon.Actualizar(n);
        await _uow.GuardarCambiosAsync(ct);
        return n.Id;
    }
}

internal sealed class ListarPendientesHandler : IManejadorConsulta<ListarPendientes, IReadOnlyList<NotificacionDto>>
{
    private readonly INotificacionRepositorio _buzon;
    public ListarPendientesHandler(INotificacionRepositorio buzon) => _buzon = buzon;

    public async Task<Resultado<IReadOnlyList<NotificacionDto>>> Handle(ListarPendientes q, CancellationToken ct)
    {
        var lista = await _buzon.ListarPendientesAsync(q.SucursalId, ct);
        IReadOnlyList<NotificacionDto> dtos = lista
            .Select(n => new NotificacionDto(n.Id, n.Tipo.ToString(), n.Mensaje, n.Fecha, n.ReferenciaId))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<NotificacionDto>>.Exitoso(dtos);
    }
}
