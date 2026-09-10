using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarCargos(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.CargoDto>>;
