using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Creditos.Consultas;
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

    public async Task<Resultado<DestinoNotificacion>> ResolverAsync(NotificacionDto aviso, CancellationToken ct)
    {
        if (aviso.ReferenciaId is not { } referencia || referencia == Guid.Empty)
            return DomainError.Invalid("Este aviso no tiene una operación vinculada. Puede marcarlo como leído manualmente.");
        if (aviso.Tipo is "CreditoPorAprobar" or "CuotaVencida" or "ProvisionGenerada")
        {
            if (!PermisosPorRuta.PuedeNavegar(Rutas.Prestamos, tienePermiso))
                return DomainError.Forbidden("Su usuario no tiene permiso para consultar este crédito.");
            var credito = await EnviarAsync(new ObtenerCredito(referencia), ct);
            var reestructura = false;
            if (!credito.EsExitoso && aviso.Tipo == "CreditoPorAprobar"
                && credito.Errores.All(e => e.Codigo == "NOT_FOUND"))
            {
                var solicitud = await EnviarAsync(new ObtenerCreditoDeSolicitud(referencia), ct);
                if (!solicitud.EsExitoso)
                    return DomainError.Invalid("La solicitud vinculada ya no está disponible o no se pudo consultar. El aviso sigue pendiente.");
                credito = await EnviarAsync(new ObtenerCredito(solicitud.Valor), ct);
                reestructura = true;
            }
            if (!credito.EsExitoso)
                return DomainError.Invalid("El crédito vinculado ya no está disponible o no se pudo consultar. El aviso sigue pendiente.");
            if (aviso.SucursalId is { } agencia && credito.Valor.SucursalId != agencia)
                return DomainError.Invalid("El crédito vinculado no pertenece a la agencia del aviso. El aviso sigue pendiente.");
            var ruta = aviso.Tipo == "ProvisionGenerada" ? Rutas.CarteraCredito
                : reestructura ? Rutas.Restructuracion
                : aviso.Tipo == "CreditoPorAprobar" && credito.Valor.PuedeAprobarse
                    && PermisosPorRuta.PuedeNavegar(Rutas.AprobacionCredito, tienePermiso) ? Rutas.AprobacionCredito
                : Rutas.Prestamos;
            if (!PermisosPorRuta.PuedeNavegar(ruta, tienePermiso))
                return DomainError.Forbidden("No tiene permiso para abrir la operación vinculada. El aviso sigue pendiente.");
            return new DestinoNotificacion(ruta, new CreditoParams(credito.Valor.Id, reestructura ? referencia : null));
        }
        if (aviso.Tipo == "TurnoSinCerrar")
        {
            if (!PermisosPorRuta.PuedeNavegar(Rutas.HistorialTurnos, tienePermiso))
                return DomainError.Forbidden("Su usuario no tiene permiso para consultar este turno.");
            var turnos = await EnviarAsync(new ListarTurnos(), ct);
            if (!turnos.EsExitoso || !turnos.Valor.Any(t => t.Id == referencia))
                return DomainError.Invalid("El turno vinculado ya no está disponible o no se pudo consultar. El aviso sigue pendiente.");
            if (aviso.SucursalId is { } agencia)
            {
                var turno = turnos.Valor.Single(t => t.Id == referencia);
                var cajas = await EnviarAsync(new ListarCajas(), ct);
                if (!cajas.EsExitoso || !cajas.Valor.Any(c => c.Id == turno.CajaId && c.SucursalId == agencia))
                    return DomainError.Invalid("El turno vinculado no pertenece a la agencia del aviso o no se pudo comprobar. El aviso sigue pendiente.");
            }
            return new DestinoNotificacion(Rutas.HistorialTurnos, new TurnoCajaParams(referencia));
        }
        return DomainError.Invalid("Este tipo de aviso todavía no tiene una pantalla vinculada.");
    }
}
