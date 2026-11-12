using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ObtenerCanastaProductoCreditoHandler(
    IProductoCreditoRepositorio productos,
    IMapeoProductoCanastaRepositorio mapeos,
    ICanastaMoraRepositorio canastas) : IManejadorConsulta<ObtenerCanastaProductoCredito, CanastaMoraDto?>
{
    public async Task<Resultado<CanastaMoraDto?>> Handle(ObtenerCanastaProductoCredito consulta, CancellationToken ct)
    {
        if (await productos.ObtenerPorIdAsync(consulta.ProductoId, ct) is null)
            return DomainError.NotFound("Producto de crédito", consulta.ProductoId);
        var mapeo = await mapeos.ObtenerPorProductoAsync(consulta.ProductoId, ct);
        if (mapeo is null) return Resultado<CanastaMoraDto?>.Exitoso(null);
        var canasta = await canastas.ObtenerPorIdAsync(mapeo.CanastaId, ct);
        return canasta is null
            ? DomainError.NotFound("Canasta de mora", mapeo.CanastaId)
            : Resultado<CanastaMoraDto?>.Exitoso(CatalogosMapper.ADto(canasta));
    }
}
