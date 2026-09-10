using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Consultas;

public sealed record ListarCuentasAhorro(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CuentaAhorroDto>>;
