using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ListarProductosCreditoHandler(IProductoCreditoRepositorio productos)
    : IManejadorConsulta<ListarProductosCredito, IReadOnlyList<Dtos.ProductoCreditoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.ProductoCreditoDto>>> Handle(
        ListarProductosCredito consulta, CancellationToken ct)
    {
        var items = await productos.ListarAsync(consulta.SoloActivos, ct);
        return items.Select(ProductosMapper.ADto).ToList().AsReadOnly();
    }
}
