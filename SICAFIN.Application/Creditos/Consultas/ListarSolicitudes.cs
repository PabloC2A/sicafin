using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Consultas;

public sealed record SolicitudReestructuraDto(
    Guid Id,
    Guid CreditoId,
    string Tipo,
    int MesesExtra,
    int MesesGracia,
    decimal? NuevaTasaAnual,
    string Motivo,
    string Estado,
    string SolicitadoPor,
    DateOnly FechaSolicitud);

public sealed record ListarSolicitudesReestructura(Guid CreditoId)
    : IConsulta<IReadOnlyList<SolicitudReestructuraDto>>;
