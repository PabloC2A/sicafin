using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ListarProductosAhorroHandler(IProductoAhorroRepositorio productos)
    : IManejadorConsulta<ListarProductosAhorro, IReadOnlyList<Dtos.ProductoAhorroDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.ProductoAhorroDto>>> Handle(
        ListarProductosAhorro consulta, CancellationToken ct)
    {
        var items = await productos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(ProductosMapper.ADto).ToList().AsReadOnly();
    }
}
