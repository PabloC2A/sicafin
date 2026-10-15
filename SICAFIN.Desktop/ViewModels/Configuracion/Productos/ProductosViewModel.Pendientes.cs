using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class ProductosViewModel
{
    public ObservableCollection<ProductoPendienteDto> ProductosPendientes { get; } = [];
    public bool HayProductosPendientes => ProductosPendientes.Count != 0;
    public string ResumenPendientes => ProductosPendientes.Count == 1
        ? "1 producto necesita configuración antes de operar."
        : $"{ProductosPendientes.Count} productos necesitan configuración antes de operar.";

    private async Task CargarPendientesAsync(CancellationToken ct)
    {
        var resultado = await _mediador.Send(new ListarProductosPendientesDeHabilitar(), ct);
        if (!resultado.EsExitoso)
        {
            _navigationStore.MostrarErrores(resultado.Errores);
            return;
        }

        ProductosPendientes.Clear();
        foreach (var pendiente in resultado.Valor) ProductosPendientes.Add(pendiente);
        OnPropertyChanged(nameof(HayProductosPendientes));
        OnPropertyChanged(nameof(ResumenPendientes));
    }

    private async Task CargarAhorroYPendientesAsync(CancellationToken ct)
    {
        await CargarProductosAhorroAsync(ct);
        await CargarPendientesAsync(ct);
    }

    private async Task CargarCreditoYPendientesAsync(CancellationToken ct)
    {
        await CargarProductosCreditoAsync(ct);
        await CargarPendientesAsync(ct);
    }

    private async Task CargarAporteYPendientesAsync(CancellationToken ct)
    {
        await CargarProductosAporteAsync(ct);
        await CargarPendientesAsync(ct);
    }

    [RelayCommand]
    private void ResolverProductoPendiente(ProductoPendienteDto pendiente)
    {
        switch (pendiente.Tipo)
        {
            case "Ahorro":
                ActivarTab(1);
                if (ProductosAhorro.FirstOrDefault(p => p.Id == pendiente.ProductoId) is { } ahorro) AbrirRolesAhorro(ahorro);
                break;
            case "Credito":
                ActivarTab(0);
                if (ProductosCredito.FirstOrDefault(p => p.Id == pendiente.ProductoId) is { } credito) AbrirRolesCredito(credito);
                break;
            case "Aporte":
                ActivarTab(2);
                if (ProductosAporte.FirstOrDefault(p => p.Id == pendiente.ProductoId) is { } aporte) AbrirRolesAporte(aporte);
                break;
        }
    }
}
