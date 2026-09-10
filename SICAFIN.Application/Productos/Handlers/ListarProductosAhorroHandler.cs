using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ListarProductosAhorroHandler
    : IManejadorConsulta<ListarProductosAhorro, IReadOnlyList<Dtos.ProductoAhorroDto>>
{
    private readonly IProductoAhorroRepositorio _productos;

    public ListarProductosAhorroHandler(IProductoAhorroRepositorio productos)
    {
        _productos = productos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.ProductoAhorroDto>>> Handle(
        ListarProductosAhorro consulta, CancellationToken ct)
    {
        var items = await _productos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(ProductosMapper.ADto).ToList().AsReadOnly();
    }
}
