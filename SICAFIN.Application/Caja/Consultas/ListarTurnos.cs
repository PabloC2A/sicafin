using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Consultas;

public sealed record ListarTurnos(Guid? CajaId = null, bool? SoloAbiertos = null)
    : IConsulta<IReadOnlyList<Dtos.TurnoCajaDto>>;
