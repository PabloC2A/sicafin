using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.Services;

public sealed record DestinoNotificacion(string Ruta, object Parametro);

/// <summary>Valida permisos y referencias estructuradas antes de cambiar de pantalla.</summary>
public sealed class ResolvedorDestinoNotificacion(IMediator mediador, Func<string, bool> tienePermiso, SesionActual? sesion = null)
{
    private readonly SesionActual _sesion = sesion ?? new SesionActual();
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(mediador, solicitud, _sesion, () => true, CancellationToken.None, ct);

    internal static bool PuedeMostrarDestino(NotificacionDto aviso, Func<string, bool> puedeNavegar) =>
        aviso.ReferenciaId is { } referencia && referencia != Guid.Empty && (aviso.Tipo switch
        {
            "CreditoPorAprobar" or "CuotaVencida" => puedeNavegar(Rutas.Prestamos),
            "ProvisionGenerada" => puedeNavegar(Rutas.Prestamos) && puedeNavegar(Rutas.CarteraCredito),
            "TurnoSinCerrar" => puedeNavegar(Rutas.HistorialTurnos),
            _ => false,
        });

    public async Task<Resultado<DestinoNotificacion>> ResolverAsync(NotificacionDto aviso, CancellationToken ct)
    {
        if (aviso.ReferenciaId is not { } referencia || referencia == Guid.Empty)
            return DomainError.Invalid("Este aviso no tiene una operación vinculada. Puede marcarlo como leído manualmente.");
        if (aviso.Tipo is "CreditoPorAprobar" or "CuotaVencida" or "ProvisionGenerada")
            return await ResolverCreditoAsync(aviso, referencia, ct);
        if (aviso.Tipo == "TurnoSinCerrar")
            return await ResolverTurnoAsync(aviso, referencia, ct);
        return DomainError.Invalid("Este tipo de aviso todavía no tiene una pantalla vinculada.");
    }

    private async Task<Resultado<DestinoNotificacion>> ResolverCreditoAsync(NotificacionDto aviso, Guid referencia, CancellationToken ct)
    {
        if (!PermisosPorRuta.PuedeNavegar(Rutas.Prestamos, tienePermiso))
            return DomainError.Forbidden("Su usuario no tiene permiso para consultar este crédito.");

        var (credito, reestructura, errorSolicitud) = await ConsultarCreditoOReestructuraAsync(aviso.Tipo, referencia, ct);
        if (errorSolicitud is not null) return errorSolicitud;
        if (!credito.EsExitoso)
            return DomainError.Invalid("El crédito vinculado ya no está disponible o no se pudo consultar.");
        if (aviso.SucursalId is { } agencia && credito.Valor.SucursalId != agencia)
            return DomainError.Invalid("El crédito vinculado no pertenece a la agencia del aviso.");

        var ruta = SeleccionarRutaCredito(aviso.Tipo, reestructura, credito.Valor.PuedeAprobarse);
        if (!PermisosPorRuta.PuedeNavegar(ruta, tienePermiso))
            return DomainError.Forbidden("No tiene permiso para abrir la operación vinculada.");
        return new DestinoNotificacion(ruta, new CreditoParams(credito.Valor.Id, reestructura ? referencia : null));
    }

    private async Task<(Resultado<CreditoDto> Credito, bool Reestructura, DomainError? Error)> ConsultarCreditoOReestructuraAsync(
        string tipo, Guid referencia, CancellationToken ct)
    {
        var credito = await EnviarAsync(new ObtenerCredito(referencia), ct);
        if (credito.EsExitoso || tipo != "CreditoPorAprobar" || !credito.Errores.All(e => e.Codigo == "NOT_FOUND"))
            return (credito, false, null);

        var solicitud = await EnviarAsync(new ObtenerCreditoDeSolicitud(referencia), ct);
        if (!solicitud.EsExitoso)
            return (credito, false, DomainError.Invalid("La solicitud vinculada ya no está disponible o no se pudo consultar."));

        return (await EnviarAsync(new ObtenerCredito(solicitud.Valor), ct), true, null);
    }

    private string SeleccionarRutaCredito(string tipo, bool reestructura, bool puedeAprobarse) => tipo switch
    {
        "ProvisionGenerada" => Rutas.CarteraCredito,
        _ when reestructura => Rutas.Restructuracion,
        "CreditoPorAprobar" when puedeAprobarse && PermisosPorRuta.PuedeNavegar(Rutas.AprobacionCredito, tienePermiso) => Rutas.AprobacionCredito,
        _ => Rutas.Prestamos
    };

    private async Task<Resultado<DestinoNotificacion>> ResolverTurnoAsync(NotificacionDto aviso, Guid referencia, CancellationToken ct)
    {
        if (!PermisosPorRuta.PuedeNavegar(Rutas.HistorialTurnos, tienePermiso))
            return DomainError.Forbidden("Su usuario no tiene permiso para consultar este turno.");

        var turnos = await EnviarAsync(new ListarTurnos(), ct);
        var turno = turnos.EsExitoso ? turnos.Valor.FirstOrDefault(t => t.Id == referencia) : null;
        if (turno is null)
            return DomainError.Invalid("El turno vinculado ya no está disponible o no se pudo consultar.");

        if (aviso.SucursalId is { } agencia)
        {
            var cajas = await EnviarAsync(new ListarCajas(), ct);
            if (!cajas.EsExitoso || !cajas.Valor.Any(c => c.Id == turno.CajaId && c.SucursalId == agencia))
                return DomainError.Invalid("El turno vinculado no pertenece a la agencia del aviso o no se pudo comprobar.");
        }
        return new DestinoNotificacion(Rutas.HistorialTurnos, new TurnoCajaParams(referencia));
    }
}
