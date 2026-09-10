using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class MapearProductoCanastaHandler
    : IManejadorComando<MapearProductoCanasta, Guid>
{
    private readonly IProductoCreditoRepositorio _productos;
    private readonly ICanastaMoraRepositorio _canastas;
    private readonly IMapeoProductoCanastaRepositorio _mapeos;
    private readonly IUnitOfWork _unitOfWork;

    public MapearProductoCanastaHandler(
        IProductoCreditoRepositorio productos,
        ICanastaMoraRepositorio canastas,
        IMapeoProductoCanastaRepositorio mapeos,
        IUnitOfWork unitOfWork)
    {
        _productos = productos;
        _canastas = canastas;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(MapearProductoCanasta comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var producto = await _productos.ObtenerPorIdAsync(comando.ProductoCreditoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de crédito", comando.ProductoCreditoId);

        var canasta = await _canastas.ObtenerPorIdAsync(comando.CanastaId, ct);
        if (canasta is null)
            return DomainError.NotFound("Canasta de mora", comando.CanastaId);

        var existente = await _mapeos.ObtenerPorProductoAsync(comando.ProductoCreditoId, ct);
        if (existente is not null)
            return DomainError.Conflict("El producto ya tiene canasta asignada.");

        try
        {
            var mapeo = MapeoProductoCanasta.Crear(comando.ProductoCreditoId, comando.CanastaId);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _mapeos.AgregarAsync(mapeo, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
