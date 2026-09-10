using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarMediosPagoHandler
    : IManejadorConsulta<ListarMediosPago, IReadOnlyList<Dtos.MedioPagoDto>>
{
    private readonly IMedioPagoRepositorio _medios;

    public ListarMediosPagoHandler(IMedioPagoRepositorio medios)
    {
        _medios = medios;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.MedioPagoDto>>> Handle(
        ListarMediosPago consulta, CancellationToken ct)
    {
        var items = await _medios.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
