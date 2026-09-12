using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ActualizarProductoCreditoHandler(
    IProductoCreditoRepositorio productos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarProductoCredito, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarProductoCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de crédito", comando.ProductoId);

        try
        {
            producto.Actualizar(comando.TasaInteresAnual, comando.MontoMinimo,
                comando.MontoMaximo, comando.PlazoMaximoMeses, comando.TasaMoraAnual,
                comando.BaseMoraAnualDias ?? producto.BaseMoraAnualDias);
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
