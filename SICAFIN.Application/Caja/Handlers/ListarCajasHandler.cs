using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class ListarCajasHandler(ICajaRepositorio cajas)
    : IManejadorConsulta<ListarCajas, IReadOnlyList<Dtos.CajaDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CajaDto>>> Handle(
        ListarCajas consulta, CancellationToken ct)
    {
        var items = await cajas.ListarAsync(consulta.SoloActivas, ct);
        return items.Select(CajaMapper.ADto).ToList().AsReadOnly();
    }
}
