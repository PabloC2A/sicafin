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
