using SICAFIN.Application.Common;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Application.Notificaciones;

public sealed record MarcarNotificacionLeida(Guid NotificacionId, string UsuarioId) : IComando<Guid>;
public sealed record ListarPendientes(Guid SucursalId) : IConsulta<IReadOnlyList<NotificacionDto>>;
public sealed record NotificacionDto(Guid Id, string Tipo, string Mensaje, DateOnly Fecha, Guid? ReferenciaId);
