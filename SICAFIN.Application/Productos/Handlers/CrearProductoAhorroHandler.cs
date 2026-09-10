using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class CrearProductoAhorroHandler
    : IManejadorComando<CrearProductoAhorro, Guid>
{
    private readonly IProductoAhorroRepositorio _productos;
    private readonly IUnitOfWork _unitOfWork;

    public CrearProductoAhorroHandler(IProductoAhorroRepositorio productos, IUnitOfWork unitOfWork)
    {
        _productos = productos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearProductoAhorro comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");
        if (!Enum.TryParse<TipoProductoAhorro>(comando.Tipo, true, out var tipo))
            return DomainError.Invalid($"Tipo de producto '{comando.Tipo}' no válido (Vista, PlazoFijo, Programado).");

        var existente = await _productos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un producto de ahorro '{comando.Nombre}'.");

        try
        {
            var producto = ProductoAhorro.Crear(comando.Nombre, tipo, comando.TasaInteresAnual,
                comando.SaldoMinimoApertura, comando.PlazoMeses, comando.Descripcion);
            producto.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _productos.AgregarAsync(producto, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
