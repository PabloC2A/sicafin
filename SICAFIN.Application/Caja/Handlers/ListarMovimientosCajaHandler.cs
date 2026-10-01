using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class ListarMovimientosCajaHandler(ITurnoCajaRepositorio turnos)
    : IManejadorConsulta<ListarMovimientosCaja, IReadOnlyList<Dtos.MovimientoCajaDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.MovimientoCajaDto>>> Handle(
        ListarMovimientosCaja consulta, CancellationToken ct)
    {
        var items = await turnos.ListarMovimientosAsync(consulta.Desde, consulta.Hasta, ct);
        return items.Select(CajaMapper.ADto).ToList().AsReadOnly();
    }
}
