using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class ListarTurnosHandler
    : IManejadorConsulta<ListarTurnos, IReadOnlyList<Dtos.TurnoCajaDto>>
{
    private readonly ITurnoCajaRepositorio _turnos;

    public ListarTurnosHandler(ITurnoCajaRepositorio turnos)
    {
        _turnos = turnos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.TurnoCajaDto>>> Handle(
        ListarTurnos consulta, CancellationToken ct)
    {
        var items = await _turnos.ListarAsync(consulta.CajaId, consulta.SoloAbiertos, ct);
        return items.Select(CajaMapper.ADto).ToList().AsReadOnly();
    }
}
