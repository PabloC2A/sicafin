using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;

namespace SICAFIN.Application.Contabilidad.Consultas;

public sealed record ConsultarBalanceComprobacion(
    int Anio,
    int Mes
) : IConsulta<IReadOnlyList<BalanceLineaDto>>;
