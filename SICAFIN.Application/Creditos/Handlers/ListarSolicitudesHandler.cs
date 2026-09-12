using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ListarSolicitudesReestructuraHandler(
    ISolicitudReestructuraRepositorio solicitudes)
    : IManejadorConsulta<ListarSolicitudesReestructura, IReadOnlyList<SolicitudReestructuraDto>>
{
    public async Task<Resultado<IReadOnlyList<SolicitudReestructuraDto>>> Handle(
        ListarSolicitudesReestructura q, CancellationToken ct)
    {
        if (q.CreditoId == Guid.Empty)
            return DomainError.Invalid("El crédito es obligatorio.");
        var lista = await solicitudes.ListarPorCreditoAsync(q.CreditoId, ct);
        IReadOnlyList<SolicitudReestructuraDto> dtos = lista
            .Select(s => new SolicitudReestructuraDto(s.Id, s.CreditoId, s.Tipo.ToString(),
                s.MesesExtra, s.MesesGracia, s.NuevaTasaAnual, s.Motivo, s.Estado.ToString(),
                s.SolicitadoPor, s.FechaSolicitud))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<SolicitudReestructuraDto>>.Exitoso(dtos);
    }
}
