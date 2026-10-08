using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class AgregarTramoTasaAhorroHandler(
    IProductoAhorroRepositorio productos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AgregarTramoTasaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AgregarTramoTasaAhorro comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        try
        {
            producto.AgregarTramoTasa(comando.Desde, comando.Hasta, comando.Tasa);
            producto.EstablecerModificadoPor(comando.UsuarioId.Trim());
            productos.Actualizar(producto);
            await unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
