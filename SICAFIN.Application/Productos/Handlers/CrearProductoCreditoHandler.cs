using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class CrearProductoCreditoHandler
    : IManejadorComando<CrearProductoCredito, Guid>
{
    private readonly IProductoCreditoRepositorio _productos;
    private readonly IUnitOfWork _unitOfWork;

    public CrearProductoCreditoHandler(IProductoCreditoRepositorio productos, IUnitOfWork unitOfWork)
    {
        _productos = productos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearProductoCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        var existente = await _productos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un producto de crédito '{comando.Nombre}'.");

        try
        {
            var producto = ProductoCredito.Crear(comando.Nombre, comando.TasaInteresAnual,
                comando.MontoMinimo, comando.MontoMaximo, comando.PlazoMaximoMeses,
                comando.TasaMoraAnual, comando.RequiereGarante, comando.Descripcion,
                baseMoraAnualDias: comando.BaseMoraAnualDias);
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
