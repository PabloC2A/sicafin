using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ListarConfiguracionesHandler
    : IManejadorConsulta<ListarConfiguraciones, IReadOnlyList<Dtos.ConfiguracionDto>>
{
    private readonly IConfiguracionRepositorio _configuraciones;

    public ListarConfiguracionesHandler(IConfiguracionRepositorio configuraciones)
    {
        _configuraciones = configuraciones;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.ConfiguracionDto>>> Handle(
        ListarConfiguraciones consulta, CancellationToken ct)
    {
        var items = await _configuraciones.ListarAsync(ct);
        return items.Select(CatalogosMapper.ADto).ToList().AsReadOnly();
    }
}
