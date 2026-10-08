using MediatR;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

/// <summary>
/// Envoltura para publicar eventos de dominio vía MediatR después del commit.
/// Los consumidores deben ser idempotentes; las operaciones que exigen
/// atomicidad con su asiento (puente contable) no usan eventos sino llamada
/// directa en el mismo UnitOfWork.
/// </summary>
public sealed record NotificacionDominio<TEvento>(TEvento Evento) : INotification
    where TEvento : IDominioEvento;

/// <summary>
/// Fábrica de notificaciones con el tipo concreto del evento (no la interfaz):
/// así MediatR sí resuelve los handlers tipados del evento real.
/// </summary>
public static class NotificacionesDominio
{
    public static INotification ParaEvento(IDominioEvento evento)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return (INotification)Activator.CreateInstance(
            typeof(NotificacionDominio<>).MakeGenericType(evento.GetType()), evento)!;
    }
}
