using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class AsociarCargoAProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    ICargoRepositorio catalogo,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AsociarCargoAProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AsociarCargoAProductoAhorro comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        var cargo = await catalogo.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        // Las definiciones de los cargos que el producto ya tiene: la regla del cargo anual único las necesita.
        var asociados = new List<Cargo>(producto.Cargos.Count);
        foreach (var asociado in producto.Cargos)
        {
            var definicion = await catalogo.ObtenerPorIdAsync(asociado.CargoId, ct);
            if (definicion is not null)
                asociados.Add(definicion);
        }

        try
        {
            producto.AsociarCargo(cargo, asociados);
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

internal sealed class QuitarCargoDeProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<QuitarCargoDeProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(QuitarCargoDeProductoAhorro comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        try
        {
            producto.QuitarCargo(comando.CargoId);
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
