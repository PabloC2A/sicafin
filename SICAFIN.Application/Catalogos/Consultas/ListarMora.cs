using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarCanastasMora : IConsulta<IReadOnlyList<Dtos.CanastaMoraDto>>;

public sealed record ListarRangosMora : IConsulta<IReadOnlyList<Dtos.RangoMoraDto>>;
