using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarFeriadosHandler(IFeriadoRepositorio feriados)
    : IManejadorConsulta<ListarFeriados, IReadOnlyList<Dtos.FeriadoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.FeriadoDto>>> Handle(
        ListarFeriados consulta, CancellationToken ct)
    {
        var items = await feriados.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
