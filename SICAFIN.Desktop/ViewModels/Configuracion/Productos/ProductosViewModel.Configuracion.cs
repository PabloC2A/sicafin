using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Productos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class ProductosViewModel
{
    private bool PuedeConfigurarCanastaCredito(ProductoCreditoDto? producto) =>
        producto is not null && PuedeGestionarCargos;

    private bool PuedeConfigurarRetencionAhorro(ProductoAhorroDto? producto) =>
        producto is not null && PuedeGestionarCargos;

    [RelayCommand(CanExecute = nameof(PuedeConfigurarCanastaCredito))]
    private void ConfigurarCanastaCredito(ProductoCreditoDto? producto)
    {
        if (producto is null || !PuedeGestionarCargos) return;
        _navigationStore.ShowModal(new ConfiguracionProductoViewModel(_mediador, _sesion, _navigationStore,
            producto.Id, producto.Nombre, true, false, null, CargarCreditoYPendientesAsync));
    }

    [RelayCommand(CanExecute = nameof(PuedeConfigurarRetencionAhorro))]
    private void ConfigurarRetencionAhorro(ProductoAhorroDto? producto)
    {
        if (producto is null || !PuedeGestionarCargos) return;
        _navigationStore.ShowModal(new ConfiguracionProductoViewModel(_mediador, _sesion, _navigationStore,
            producto.Id, producto.Nombre, false, producto.RetieneImpuesto, producto.GrupoImpuestoId, CargarAhorroYPendientesAsync));
    }
}
