using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarResumenesAnuales(int Anio) : IConsulta<IReadOnlyList<Dtos.ResumenAnualDto>>;
