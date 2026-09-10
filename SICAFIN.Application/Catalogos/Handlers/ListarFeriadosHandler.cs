using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarFeriadosHandler
    : IManejadorConsulta<ListarFeriados, IReadOnlyList<Dtos.FeriadoDto>>
{
    private readonly IFeriadoRepositorio _feriados;

    public ListarFeriadosHandler(IFeriadoRepositorio feriados)
    {
        _feriados = feriados;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.FeriadoDto>>> Handle(
        ListarFeriados consulta, CancellationToken ct)
    {
        var items = await _feriados.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
