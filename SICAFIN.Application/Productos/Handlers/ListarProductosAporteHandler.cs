using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ListarProductosAporteHandler
    : IManejadorConsulta<ListarProductosAporte, IReadOnlyList<Dtos.ProductoAporteDto>>
{
    private readonly IProductoAporteRepositorio _productos;

    public ListarProductosAporteHandler(IProductoAporteRepositorio productos)
    {
        _productos = productos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.ProductoAporteDto>>> Handle(
        ListarProductosAporte consulta, CancellationToken ct)
    {
        var items = await _productos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(ProductosMapper.ADto).ToList().AsReadOnly();
    }
}
