using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarMonedas(bool SoloActivas = false) : IConsulta<IReadOnlyList<Dtos.MonedaDto>>;
