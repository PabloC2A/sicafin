using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ListarSolicitudesReestructuraHandler
    : IManejadorConsulta<ListarSolicitudesReestructura, IReadOnlyList<SolicitudReestructuraDto>>
{
    private readonly ISolicitudReestructuraRepositorio _solicitudes;

    public ListarSolicitudesReestructuraHandler(ISolicitudReestructuraRepositorio solicitudes)
        => _solicitudes = solicitudes;

    public async Task<Resultado<IReadOnlyList<SolicitudReestructuraDto>>> Handle(
        ListarSolicitudesReestructura q, CancellationToken ct)
    {
        if (q.CreditoId == Guid.Empty)
            return DomainError.Invalid("El crédito es obligatorio.");
        var lista = await _solicitudes.ListarPorCreditoAsync(q.CreditoId, ct);
        IReadOnlyList<SolicitudReestructuraDto> dtos = lista
            .Select(s => new SolicitudReestructuraDto(s.Id, s.CreditoId, s.Tipo.ToString(),
                s.MesesExtra, s.MesesGracia, s.NuevaTasaAnual, s.Motivo, s.Estado.ToString(),
                s.SolicitadoPor, s.FechaSolicitud))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<SolicitudReestructuraDto>>.Exitoso(dtos);
    }
}
