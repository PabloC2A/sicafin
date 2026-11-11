using SICAFIN.Application.Productos.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class ProductosViewModel
{
    public bool PuedeConfigurarContabilidad => _sesion.Tiene(Permisos.ContabilidadConsultar);
    public bool PuedeGestionarCargos => _sesion.Tiene(Permisos.CatalogosGestionar);

    public void AbrirRolesAhorro(ProductoAhorroDto producto)
    {
        if (producto is null || !PuedeConfigurarContabilidad) return;
        bool sobregiro = producto.Terminos?.PermiteSobregiro == true;
        bool inactividad = producto.Inactividad?.SeguimientoActivo == true;
        _navigationStore.ShowModal(new RolesProductoViewModel(
            _mediador, _sesion, _navigationStore, TipoProductoContable.Ahorro,
            producto.Id, producto.Nombre, producto.Estado, sobregiro, inactividad, CargarAhorroYPendientesAsync));
    }

    public void AbrirRolesCredito(ProductoCreditoDto producto)
    {
        if (producto is null || !PuedeConfigurarContabilidad) return;
        _navigationStore.ShowModal(new RolesProductoViewModel(
            _mediador, _sesion, _navigationStore, TipoProductoContable.Credito,
            producto.Id, producto.Nombre, producto.Estado, false, false, CargarCreditoYPendientesAsync));
    }

    public void AbrirRolesAporte(ProductoAporteDto producto)
    {
        if (producto is null || !PuedeConfigurarContabilidad) return;
        _navigationStore.ShowModal(new RolesProductoViewModel(
            _mediador, _sesion, _navigationStore, TipoProductoContable.Aporte,
            producto.Id, producto.Nombre, producto.Estado, false, false, CargarAporteYPendientesAsync));
    }
}
