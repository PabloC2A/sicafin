using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ObtenerCreditoDeSolicitudHandler(ISolicitudReestructuraRepositorio solicitudes)
    : IManejadorConsulta<ObtenerCreditoDeSolicitud, Guid>
{
    public async Task<Resultado<Guid>> Handle(ObtenerCreditoDeSolicitud consulta, CancellationToken ct)
    {
        if (consulta.SolicitudId == Guid.Empty) return DomainError.Invalid("La solicitud es obligatoria.");
        var solicitud = await solicitudes.ObtenerPorIdAsync(consulta.SolicitudId, ct);
        return solicitud is null ? DomainError.NotFound("Solicitud", consulta.SolicitudId) : solicitud.CreditoId;
    }
}
