using SICAFIN.Application.Common;

namespace SICAFIN.Application.Creditos.Consultas;

public sealed record ListarCreditos(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CreditoDto>>;
