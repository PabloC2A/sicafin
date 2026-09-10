using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarConfiguraciones : IConsulta<IReadOnlyList<Dtos.ConfiguracionDto>>;
