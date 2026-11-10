using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class HabilitarProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    IMapeoRolProductoRepositorio roles,
    IUnitOfWork unitOfWork)
    : IManejadorComando<HabilitarProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(HabilitarProductoAhorro comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        var configurados = (await roles.ListarPorProductoAsync(producto.Id, ct))
            .Where(m => m.MedioPagoId == MapeoRolProducto.CanalPorDefecto)
            .Select(m => m.Rol)
            .ToHashSet();
        var faltantes = RolContableAhorroExtensiones.Requeridos(
                producto.Terminos.PermiteSobregiro, producto.Inactividad.SeguimientoActivo)
            .Where(r => !configurados.Contains(r))
            .ToList();
        if (faltantes.Count > 0)
            return DomainError.BusinessRule(
                "No se puede habilitar el producto: faltan las cuentas contables de " +
                string.Join(", ", faltantes.Select(r => r.Nombre())) + ".");

        producto.Habilitar();
        producto.EstablecerModificadoPor(comando.UsuarioId.Trim());
        productos.Actualizar(producto);
        await unitOfWork.GuardarCambiosAsync(ct);
        return producto.Id;
    }
}
