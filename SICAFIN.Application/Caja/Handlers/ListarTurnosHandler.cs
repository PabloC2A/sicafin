using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class ListarTurnosHandler(ITurnoCajaRepositorio turnos)
    : IManejadorConsulta<ListarTurnos, IReadOnlyList<Dtos.TurnoCajaDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.TurnoCajaDto>>> Handle(
        ListarTurnos consulta, CancellationToken ct)
    {
        var items = await turnos.ListarAsync(consulta.CajaId, consulta.SoloAbiertos, ct);
        return items.Select(CajaMapper.ADto).ToList().AsReadOnly();
    }
}
