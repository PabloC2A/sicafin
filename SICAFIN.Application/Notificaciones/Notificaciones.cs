using SICAFIN.Application.Common;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Notificaciones;

[AccesoAutenticado]
public sealed record MarcarNotificacionLeida(Guid NotificacionId, string UsuarioId) : IComando<Guid>;
[AccesoAutenticado]
public sealed record ListarPendientes(Guid SucursalId) : IConsulta<IReadOnlyList<NotificacionDto>>;

[AccesoAutenticado]
public sealed record ListarHistorialNotificaciones(int Pagina = 1, DateOnly? Desde = null, DateOnly? Hasta = null,
    IReadOnlyCollection<TipoNotificacion>? Tipos = null) : IConsulta<HistorialNotificacionesDto>;

public sealed record HistorialNotificacionesDto(IReadOnlyList<NotificacionDto> Avisos, bool HaySiguiente);

public sealed record NotificacionDto(Guid Id, string Tipo, string Mensaje, DateOnly Fecha, Guid? ReferenciaId,
    Guid? SucursalId = null, string? SucursalNombre = null)
{
    public bool Leida { get; init; }
    public bool Compartida { get; init; }
    public DateTime? LeidaEn { get; init; }
    public string? LeidaPor { get; init; }

    internal static NotificacionDto Desde(Notificacion n, string? sucursal = null)
        => new(n.Id, n.Tipo.ToString(), n.Mensaje, n.Fecha, n.ReferenciaId, n.SucursalId, sucursal)
        {
            Leida = n.Leida,
            Compartida = n.UsuarioDestinoId is null,
            LeidaEn = n.LeidaEn,
            LeidaPor = n.Leida ? n.ModificadoPor : null
        };
}
