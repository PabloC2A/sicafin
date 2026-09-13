using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class CrearProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearProductoAhorro comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoProductoAhorro>(comando.Tipo, true);

        var existente = await productos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un producto de ahorro '{comando.Nombre}'.");

        try
        {
            var producto = ProductoAhorro.Crear(comando.Nombre, tipo, comando.TasaInteresAnual,
                comando.SaldoMinimoApertura, comando.PlazoMeses, comando.Descripcion);
            producto.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await productos.AgregarAsync(producto, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
