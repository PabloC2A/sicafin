using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarCargosHandler
    : IManejadorConsulta<ListarCargos, IReadOnlyList<Dtos.CargoDto>>
{
    private readonly ICargoRepositorio _cargos;

    public ListarCargosHandler(ICargoRepositorio cargos)
    {
        _cargos = cargos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CargoDto>>> Handle(
        ListarCargos consulta, CancellationToken ct)
    {
        var items = await _cargos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
