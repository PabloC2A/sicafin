using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarFondos(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.FondoDto>>;
