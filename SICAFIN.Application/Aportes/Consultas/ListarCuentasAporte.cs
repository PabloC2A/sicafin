using SICAFIN.Application.Common;

namespace SICAFIN.Application.Aportes.Consultas;

public sealed record ListarCuentasAporte(Guid ClienteId)
    : IConsulta<IReadOnlyList<Dtos.CuentaAporteDto>>;
