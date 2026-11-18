using SICAFIN.Application.Common;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Notificaciones;

[AccesoAutenticado]
public sealed record MarcarNotificacionLeida(Guid NotificacionId, string UsuarioId) : IComando<Guid>;
[AccesoAutenticado]
public sealed record ListarPendientes(Guid SucursalId) : IConsulta<IReadOnlyList<NotificacionDto>>;
public sealed record NotificacionDto(Guid Id, string Tipo, string Mensaje, DateOnly Fecha, Guid? ReferenciaId, Guid? SucursalId = null, string? SucursalNombre = null);
