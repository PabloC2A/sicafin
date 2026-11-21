using SICAFIN.Application.Common;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Notificaciones.Handlers;

internal sealed class MarcarNotificacionLeidaHandler(INotificacionRepositorio buzon, IUnitOfWork uow, IUsuarioActual actual, IUsuarioRepositorio usuarios)
    : IManejadorComando<MarcarNotificacionLeida, Guid>
{
    public async Task<Resultado<Guid>> Handle(MarcarNotificacionLeida c, CancellationToken ct)
    {
        var n = await buzon.ObtenerPorIdAsync(c.NotificacionId, ct);
        if (n is null) return DomainError.NotFound("Notificación", c.NotificacionId);
        var usuario = await usuarios.ObtenerPorCodigoAsync(actual.Codigo, ct);
        if (usuario is null || (n.UsuarioDestinoId is { } destino && destino != usuario.Id))
            return DomainError.NotFound("Notificación", c.NotificacionId);
        n.MarcarLeida();
        n.EstablecerModificadoPor(actual.Codigo);
        buzon.Actualizar(n);
        await uow.GuardarCambiosAsync(ct);
        return n.Id;
    }
}

internal sealed class ListarPendientesHandler(INotificacionRepositorio buzon, IUsuarioActual actual, IUsuarioRepositorio usuarios)
    : IManejadorConsulta<ListarPendientes, IReadOnlyList<NotificacionDto>>
{
    public async Task<Resultado<IReadOnlyList<NotificacionDto>>> Handle(ListarPendientes q, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorCodigoAsync(actual.Codigo, ct);
        if (usuario is null) return DomainError.Forbidden("No se pudo identificar al usuario de la sesión.");
        var lista = await buzon.ListarPendientesAsync(q.SucursalId, usuario.Id, ct);
        IReadOnlyList<NotificacionDto> dtos = lista
            .Select(n => new NotificacionDto(n.Id, n.Tipo.ToString(), n.Mensaje, n.Fecha, n.ReferenciaId, n.SucursalId))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<NotificacionDto>>.Exitoso(dtos);
    }
}
