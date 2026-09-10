using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class ListarCajasHandler
    : IManejadorConsulta<ListarCajas, IReadOnlyList<Dtos.CajaDto>>
{
    private readonly ICajaRepositorio _cajas;

    public ListarCajasHandler(ICajaRepositorio cajas)
    {
        _cajas = cajas;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CajaDto>>> Handle(
        ListarCajas consulta, CancellationToken ct)
    {
        var items = await _cajas.ListarAsync(consulta.SoloActivas, ct);
        return items.Select(CajaMapper.ADto).ToList().AsReadOnly();
    }
}
