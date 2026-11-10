using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ListarProductosPendientesDeHabilitarHandler(
    IProductoAhorroRepositorio productosAhorro,
    IProductoCreditoRepositorio productosCredito,
    IProductoAporteRepositorio productosAporte,
    IMapeoRolProductoRepositorio rolesAhorro,
    IMapeoRolCreditoRepositorio rolesCredito,
    IMapeoRolAporteRepositorio rolesAporte)
    : IManejadorConsulta<ListarProductosPendientesDeHabilitar, IReadOnlyList<ProductoPendienteDto>>
{
    public async Task<Resultado<IReadOnlyList<ProductoPendienteDto>>> Handle(
        ListarProductosPendientesDeHabilitar consulta, CancellationToken ct)
    {
        var pendientes = new List<ProductoPendienteDto>();

        foreach (var producto in (await productosAhorro.ListarAsync(false, ct)).Where(p => p.Estado == EstadoProducto.SinHabilitar))
        {
            var configurados = (await rolesAhorro.ListarPorProductoAsync(producto.Id, ct))
                .Where(m => m.MedioPagoId == MapeoRolProducto.CanalPorDefecto).Select(m => m.Rol).ToHashSet();
            var faltantes = RolContableAhorroExtensiones.Requeridos(
                producto.Terminos.PermiteSobregiro, producto.Inactividad.SeguimientoActivo)
                .Where(r => !configurados.Contains(r)).Select(r => r.Nombre()).ToList();
            pendientes.Add(Pendiente("Ahorro", producto.Id, producto.Nombre, faltantes));
        }

        foreach (var producto in (await productosCredito.ListarAsync(false, ct)).Where(p => p.Estado == EstadoProducto.SinHabilitar))
        {
            var configurados = (await rolesCredito.ListarPorProductoAsync(producto.Id, ct))
                .Where(m => m.MedioPagoId == MapeoRolCredito.CanalPorDefecto).Select(m => m.Rol).ToHashSet();
            var faltantes = RolContableCreditoExtensiones.Requeridos
                .Where(r => !configurados.Contains(r)).Select(r => r.Nombre()).ToList();
            pendientes.Add(Pendiente("Credito", producto.Id, producto.Nombre, faltantes));
        }

        foreach (var producto in (await productosAporte.ListarAsync(false, ct)).Where(p => p.Estado == EstadoProducto.SinHabilitar))
        {
            var configurados = (await rolesAporte.ListarPorProductoAsync(producto.Id, ct))
                .Where(m => m.MedioPagoId == MapeoRolAporte.CanalPorDefecto).Select(m => m.Rol).ToHashSet();
            var faltantes = RolContableAporteExtensiones.Requeridos
                .Where(r => !configurados.Contains(r)).Select(r => r.Nombre()).ToList();
            pendientes.Add(Pendiente("Aporte", producto.Id, producto.Nombre, faltantes));
        }

        IReadOnlyList<ProductoPendienteDto> orden = pendientes
            .OrderBy(p => p.Tipo).ThenBy(p => p.Nombre).ToList().AsReadOnly();
        return Resultado<IReadOnlyList<ProductoPendienteDto>>.Exitoso(orden);
    }

    private static ProductoPendienteDto Pendiente(string tipo, Guid id, string nombre, List<string> faltantes) =>
        new(tipo, id, nombre, faltantes.AsReadOnly(), ListoParaHabilitar: faltantes.Count == 0);
}
