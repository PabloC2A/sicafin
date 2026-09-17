using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;

namespace SICAFIN.Application.Contabilidad.Consultas;

public sealed record ListarPlanCuentas(
    bool SoloActivas = true
) : IConsulta<IReadOnlyList<CuentaDto>>;

public sealed record ListarMapeosContables
    : IConsulta<IReadOnlyList<MapeoContableDto>>;

public sealed record ListarMapeosMediosPago
    : IConsulta<IReadOnlyList<MapeoMedioPagoDto>>;
