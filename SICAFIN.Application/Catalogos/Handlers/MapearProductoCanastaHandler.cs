using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class MapearProductoCanastaHandler(
    IProductoCreditoRepositorio productos,
    ICanastaMoraRepositorio canastas,
    IMapeoProductoCanastaRepositorio mapeos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<MapearProductoCanasta, Guid>
{
    public async Task<Resultado<Guid>> Handle(MapearProductoCanasta comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var producto = await productos.ObtenerPorIdAsync(comando.ProductoCreditoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de crédito", comando.ProductoCreditoId);

        var canasta = await canastas.ObtenerPorIdAsync(comando.CanastaId, ct);
        if (canasta is null)
            return DomainError.NotFound("Canasta de mora", comando.CanastaId);

        var existente = await mapeos.ObtenerPorProductoAsync(comando.ProductoCreditoId, ct);
        if (existente is not null)
            return DomainError.Conflict("El producto ya tiene canasta asignada.");

        try
        {
            var mapeo = MapeoProductoCanasta.Crear(comando.ProductoCreditoId, comando.CanastaId);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await mapeos.AgregarAsync(mapeo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
