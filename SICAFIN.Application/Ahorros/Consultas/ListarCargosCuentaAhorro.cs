using SICAFIN.Application.Common;

namespace SICAFIN.Application.Ahorros.Consultas;

public sealed record ListarCargosCuentaAhorro(Guid CuentaId)
    : IConsulta<IReadOnlyList<Dtos.CargoCuentaAhorroDto>>;
