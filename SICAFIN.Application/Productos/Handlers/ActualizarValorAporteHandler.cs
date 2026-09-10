using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ActualizarValorAporteHandler
    : IManejadorComando<ActualizarValorAporte, Guid>
{
    private readonly IProductoAporteRepositorio _productos;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarValorAporteHandler(IProductoAporteRepositorio productos, IUnitOfWork unitOfWork)
    {
        _productos = productos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarValorAporte comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var producto = await _productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de aporte", comando.ProductoId);

        try
        {
            producto.ActualizarValor(comando.NuevoValor);
            producto.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _productos.Actualizar(producto);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
