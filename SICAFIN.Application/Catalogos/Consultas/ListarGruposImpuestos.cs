using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarGruposImpuestos(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.GrupoImpuestoDto>>;
