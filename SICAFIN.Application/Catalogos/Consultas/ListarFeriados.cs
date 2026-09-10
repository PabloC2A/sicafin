using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarFeriados(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.FeriadoDto>>;
