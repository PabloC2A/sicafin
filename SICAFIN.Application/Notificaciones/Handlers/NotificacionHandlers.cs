using SICAFIN.Application.Common;
using SICAFIN.Domain.Clientes;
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
        if (usuario is null || (n.UsuarioDestinoId is { } destino && destino != usuario.Id) ||
            !AccesoNotificaciones.PuedeConsultar(actual, n.Tipo))
            return DomainError.NotFound("Notificación", c.NotificacionId);
        if (n.Leida) return n.Id;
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
        var tipos = AccesoNotificaciones.TiposPermitidos(actual);
        if (tipos.Length == 0) return Resultado<IReadOnlyList<NotificacionDto>>.Exitoso([]);
        var lista = await buzon.ListarPendientesAsync(q.SucursalId, usuario.Id, tipos, ct);
        IReadOnlyList<NotificacionDto> dtos = lista
            .Select(n => NotificacionDto.Desde(n))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<NotificacionDto>>.Exitoso(dtos);
    }
}

internal sealed class ListarHistorialNotificacionesHandler(INotificacionRepositorio buzon, ISucursalRepositorio sucursales,
    IUsuarioActual actual, IUsuarioRepositorio usuarios)
    : IManejadorConsulta<ListarHistorialNotificaciones, HistorialNotificacionesDto>
{
    private const int TamanoPagina = 30;

    public async Task<Resultado<HistorialNotificacionesDto>> Handle(ListarHistorialNotificaciones q, CancellationToken ct)
    {
        if (q.Pagina < 1 || q.Pagina > int.MaxValue / TamanoPagina || q.Desde > q.Hasta)
            return DomainError.Invalid("Revisa la página y el intervalo de fechas del historial.");

        var usuario = await usuarios.ObtenerPorCodigoAsync(actual.Codigo, ct);
        if (usuario is null) return DomainError.Forbidden("No se pudo identificar al usuario de la sesión.");
        var tipos = AccesoNotificaciones.TiposPermitidos(actual, q.Tipos);
        if (tipos.Length == 0) return new HistorialNotificacionesDto([], false);

        var lista = await buzon.ListarLeidasAsync(usuario.Id, tipos, q.Desde, q.Hasta,
            (q.Pagina - 1) * TamanoPagina, TamanoPagina + 1, ct);
        if (lista.Count == 0) return new HistorialNotificacionesDto([], false);

        var agencias = (await sucursales.ObtenerTodasAsync(ct)).ToDictionary(s => s.Id, s => s.Nombre);
        var dtos = lista.Take(TamanoPagina)
            .Select(n => NotificacionDto.Desde(n, agencias.GetValueOrDefault(n.SucursalId))).ToArray();
        return new HistorialNotificacionesDto(dtos, lista.Count > TamanoPagina);
    }
}

internal static class AccesoNotificaciones
{
    public static TipoNotificacion[] TiposPermitidos(IUsuarioActual actual, IReadOnlyCollection<TipoNotificacion>? filtro = null)
        => Enum.GetValues<TipoNotificacion>().Where(tipo => (filtro is null || filtro.Contains(tipo)) && PuedeConsultar(actual, tipo)).ToArray();

    // Cada tipo conserva el permiso del dato o de la tarea que anuncia.
    public static bool PuedeConsultar(IUsuarioActual usuario, TipoNotificacion tipo) => tipo switch
    {
        TipoNotificacion.CuotaVencida or TipoNotificacion.ProvisionGenerada => usuario.Tiene(Permisos.CreditosConsultar),
        TipoNotificacion.CreditoPorAprobar => usuario.Tiene(Permisos.CreditosConsultar) && usuario.Tiene(Permisos.CreditosAprobar),
        TipoNotificacion.TurnoSinCerrar => usuario.Tiene(Permisos.AhorrosOperar),
        TipoNotificacion.CierrePendiente => usuario.Tiene(Permisos.ContabilidadCerrar),
        _ => false,
    };
}
