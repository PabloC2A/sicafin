using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;

namespace SICAFIN.Application.Contabilidad.Consultas;

public sealed record ConsultarLibroDiario(
    DateOnly Desde,
    DateOnly Hasta
) : IConsulta<IReadOnlyList<LineaDiarioDto>>;
