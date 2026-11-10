using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearMapeoRolCreditoHandler(
    IMapeoRolCreditoRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IProductoCreditoRepositorio productos,
    IMedioPagoRepositorio mediosPago,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearMapeoRolCredito, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearMapeoRolCredito comando, CancellationToken ct)
    {
        if (await productos.ObtenerPorIdAsync(comando.ProductoCreditoId, ct) is null)
            return DomainError.NotFound(nameof(ProductoCredito), comando.ProductoCreditoId);

        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, comando.Rol.TiposPermitidos(), ct) is { } errorCuenta)
            return errorCuenta;

        var canal = comando.MedioPagoId ?? MapeoRolCredito.CanalPorDefecto;
        if (canal != MapeoRolCredito.CanalPorDefecto && await mediosPago.ObtenerPorIdAsync(canal, ct) is null)
            return DomainError.NotFound(nameof(MedioPago), canal);

        var existente = await mapeos.ObtenerAsync(comando.ProductoCreditoId, comando.Rol, canal, ct);
        if (existente is not null)
            return DomainError.Conflict(
                $"Ya existe una cuenta para el rol '{comando.Rol}' en ese canal de pago.");

        try
        {
            var mapeo = MapeoRolCredito.Crear(
                comando.ProductoCreditoId, comando.Rol, comando.CuentaCodigo, comando.MedioPagoId);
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
