using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Caja.Consultas;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record ListarTurnos(Guid? CajaId = null, bool? SoloAbiertos = null)
    : IConsulta<IReadOnlyList<Dtos.TurnoCajaDto>>;
