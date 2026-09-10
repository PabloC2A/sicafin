using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Consultas;

public sealed record ListarCajas(bool SoloActivas = false) : IConsulta<IReadOnlyList<Dtos.CajaDto>>;
