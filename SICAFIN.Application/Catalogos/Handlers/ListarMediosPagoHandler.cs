using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarMediosPagoHandler(IMedioPagoRepositorio medios)
    : IManejadorConsulta<ListarMediosPago, IReadOnlyList<Dtos.MedioPagoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.MedioPagoDto>>> Handle(
        ListarMediosPago consulta, CancellationToken ct)
    {
        var items = await medios.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
