using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearMapeoRolProductoHandler(
    IMapeoRolProductoRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IProductoAhorroRepositorio productos,
    IMedioPagoRepositorio mediosPago,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearMapeoRolProducto, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearMapeoRolProducto comando, CancellationToken ct)
    {
        if (await productos.ObtenerPorIdAsync(comando.ProductoId, ct) is null)
            return DomainError.NotFound(nameof(ProductoAhorro), comando.ProductoId);

        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, comando.Rol.TiposPermitidos(), ct) is { } errorCuenta)
            return errorCuenta;

        var canal = comando.MedioPagoId ?? MapeoRolProducto.CanalPorDefecto;
        if (canal != MapeoRolProducto.CanalPorDefecto && await mediosPago.ObtenerPorIdAsync(canal, ct) is null)
            return DomainError.NotFound(nameof(MedioPago), canal);

        var existente = await mapeos.ObtenerAsync(comando.ProductoId, comando.Rol, canal, ct);
        if (existente is not null)
            return DomainError.Conflict(
                $"Ya existe una cuenta para el rol '{comando.Rol}' en ese canal de pago.");

        try
        {
            var mapeo = MapeoRolProducto.Crear(comando.ProductoId, comando.Rol, comando.CuentaCodigo, comando.MedioPagoId);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await mapeos.AgregarAsync(mapeo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
