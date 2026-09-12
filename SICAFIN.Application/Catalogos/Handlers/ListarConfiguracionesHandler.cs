using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarConfiguracionesHandler(IConfiguracionRepositorio configuraciones)
    : IManejadorConsulta<ListarConfiguraciones, IReadOnlyList<Dtos.ConfiguracionDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.ConfiguracionDto>>> Handle(
        ListarConfiguraciones consulta, CancellationToken ct)
    {
        var items = await configuraciones.ListarAsync(ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
