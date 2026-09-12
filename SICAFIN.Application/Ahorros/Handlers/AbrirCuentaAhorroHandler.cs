using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class AbrirCuentaAhorroHandler(
    IClienteRepositorio clientes,
    IProductoAhorroRepositorio productos,
    ISucursalRepositorio sucursales,
    ISecuenciaCuenta secuencias,
    ICuentaAhorroRepositorio cuentas,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<AbrirCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AbrirCuentaAhorro comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que apertura es obligatorio.");

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se abren cuentas a clientes activos.");

        var producto = await productos.ObtenerPorIdAsync(comando.ProductoAhorroId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoAhorroId);
        if (!producto.Activo)
            return DomainError.BusinessRule("El producto de ahorro no está activo.");

        var sucursal = await sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        try
        {
            var secuencial = await secuencias.SiguienteAsync("AHO", sucursal.Id, ct);
            var numero = SICAFIN.Domain.Common.GeneradorNumeroCuenta.Generar("AHO", sucursal.Codigo, secuencial);

            if (await cuentas.ObtenerPorNumeroAsync(numero, ct) is not null)
                return DomainError.Conflict($"Ya existe la cuenta '{numero}'.");

            var cuenta = CuentaAhorro.Abrir(numero, cliente.Id, producto.Id,
                sucursal.Id, producto.TasaInteresAnual, fecha.Hoy);
            cuenta.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await cuentas.AgregarAsync(cuenta, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
