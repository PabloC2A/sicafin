using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class DesactivarProductoAhorroHandler
    : IManejadorComando<DesactivarProductoAhorro, Guid>
{
    private readonly IProductoAhorroRepositorio _productos;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarProductoAhorroHandler(IProductoAhorroRepositorio productos, IUnitOfWork unitOfWork)
    {
        _productos = productos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarProductoAhorro comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var producto = await _productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        producto.Desactivar(comando.Motivo);
        producto.EstablecerModificadoPor(comando.UsuarioId.Trim());
        _productos.Actualizar(producto);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return producto.Id;
    }
}
