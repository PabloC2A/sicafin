using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.Services;

public sealed record NotificationDestination(string Route, object Parameter);

/// <summary>Valida permisos y referencias estructuradas antes de cambiar de pantalla.</summary>
public sealed class NotificationDestinationResolver(IMediator mediator, Func<string, bool> tienePermiso)
{
    public async Task<Resultado<NotificationDestination>> ResolveAsync(NotificacionDto aviso, CancellationToken ct)
    {
        if (aviso.ReferenciaId is not { } referencia || referencia == Guid.Empty)
            return DomainError.Invalid("Este aviso no tiene una operación vinculada. Puede marcarlo como leído manualmente.");
        if (aviso.Tipo is "CreditoPorAprobar" or "CuotaVencida")
        {
            if (!PermisosPorRuta.PuedeNavegar(Rutas.Prestamos, tienePermiso))
                return DomainError.Forbidden("Su usuario no tiene permiso para consultar este crédito.");
            var credito = await mediator.Send(new ObtenerCredito(referencia), ct);
            var reestructura = false;
            if (!credito.EsExitoso && aviso.Tipo == "CreditoPorAprobar"
                && credito.Errores.All(e => e.Codigo == "NOT_FOUND"))
            {
                var solicitud = await mediator.Send(new ObtenerCreditoDeSolicitud(referencia), ct);
                if (!solicitud.EsExitoso)
                    return DomainError.Invalid("La solicitud vinculada ya no está disponible o no se pudo consultar. El aviso sigue pendiente.");
                credito = await mediator.Send(new ObtenerCredito(solicitud.Valor), ct);
                reestructura = true;
            }
            if (!credito.EsExitoso)
                return DomainError.Invalid("El crédito vinculado ya no está disponible o no se pudo consultar. El aviso sigue pendiente.");
            var ruta = reestructura ? Rutas.Restructuracion
                : aviso.Tipo == "CreditoPorAprobar" && credito.Valor.PuedeAprobarse
                    && PermisosPorRuta.PuedeNavegar(Rutas.AprobacionCredito, tienePermiso) ? Rutas.AprobacionCredito
                : Rutas.Prestamos;
            return new NotificationDestination(ruta, new CreditoParams(credito.Valor.Id, reestructura ? referencia : null));
        }
        if (aviso.Tipo == "TurnoSinCerrar")
        {
            if (!PermisosPorRuta.PuedeNavegar(Rutas.HistorialTurnos, tienePermiso))
                return DomainError.Forbidden("Su usuario no tiene permiso para consultar este turno.");
            var turnos = await mediator.Send(new ListarTurnos(), ct);
            if (!turnos.EsExitoso || !turnos.Valor.Any(t => t.Id == referencia))
                return DomainError.Invalid("El turno vinculado ya no está disponible o no se pudo consultar. El aviso sigue pendiente.");
            return new NotificationDestination(Rutas.HistorialTurnos, new TurnoCajaParams(referencia));
        }
        return DomainError.Invalid("Este tipo de aviso todavía no tiene una pantalla vinculada.");
    }
}
