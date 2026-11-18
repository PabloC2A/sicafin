using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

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

[RequierePermiso(Permisos.CreditosConsultar)]
public sealed record ListarSolicitudesReestructura(Guid CreditoId)
    : IConsulta<IReadOnlyList<SolicitudReestructuraDto>>;
