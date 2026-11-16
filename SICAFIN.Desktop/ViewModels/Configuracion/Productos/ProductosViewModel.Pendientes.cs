using System.Collections.ObjectModel;
using System.Collections.Generic;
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
    public IEnumerable<ProductoPendienteDto> ProductosPendientesVisibles => ProductosPendientes.Where(p =>
        (EsCredito && p.Tipo == "Credito") ||
        (EsAhorro && p.Tipo == "Ahorro") ||
        (EsAporte && p.Tipo == "Aporte"));
    public int TotalPendientesVisibles => ProductosPendientesVisibles.Count();
    public bool HayProductosPendientes => TotalPendientesVisibles != 0;
    public string ResumenPendientes => TotalPendientesVisibles == 1
        ? "1 producto necesita configuración antes de operar."
        : $"{TotalPendientesVisibles} productos necesitan configuración antes de operar.";

    private void NotificarPendientesVisibles()
    {
        OnPropertyChanged(nameof(ProductosPendientesVisibles));
        OnPropertyChanged(nameof(TotalPendientesVisibles));
        OnPropertyChanged(nameof(HayProductosPendientes));
        OnPropertyChanged(nameof(ResumenPendientes));
    }

    private async Task CargarPendientesAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ListarProductosPendientesDeHabilitar(), ct);
            if (!resultado.EsExitoso)
            {
                ProductosPendientes.Clear();
                NotificarPendientesVisibles();
                ErrorConsulta = "No se pudo actualizar la configuración pendiente de los productos.";
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            ProductosPendientes.Clear();
            if (ErrorConsulta == "No se pudo actualizar la configuración pendiente de los productos.") ErrorConsulta = null;
            foreach (var pendiente in resultado.Valor) ProductosPendientes.Add(pendiente);
            NotificarPendientesVisibles();
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarAhorroYPendientesAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        await CargarProductosAhorroAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarPendientesAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
    }

    private async Task CargarCreditoYPendientesAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        await CargarProductosCreditoAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarPendientesAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
    }

    private async Task CargarAporteYPendientesAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        await CargarProductosAporteAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        await CargarPendientesAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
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
