using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Socios;

public sealed partial class SocioRegistroViewModel
{
    [ObservableProperty] private bool _prepararCuentaAhorro;
    [ObservableProperty] private ProductoAhorroDto? _productoAhorro;
    [ObservableProperty] private string? _errorProductosAhorro;
    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];
    public string ResumenAhorro => PrepararCuentaAhorro ? ProductoAhorro?.Nombre ?? "Seleccione un producto" : "Sin apertura de ahorro";
    partial void OnPrepararCuentaAhorroChanged(bool value)
    {
        OnPropertyChanged(nameof(ResumenAhorro));
        OnPropertyChanged(nameof(EstadoPasoContacto));
        if (value && ProductosAhorro.Count == 0) IniciarCarga(CargarProductosAhorroAsync, _navigationStore.MostrarErrorInesperado);
    }
    partial void OnProductoAhorroChanged(ProductoAhorroDto? value)
    {
        ErrorProductosAhorro = null;
        OnPropertyChanged(nameof(ResumenAhorro));
        OnPropertyChanged(nameof(EstadoPasoContacto));
    }
    partial void OnErrorProductosAhorroChanged(string? value) => OnPropertyChanged(nameof(EstadoPasoContacto));
    private bool ValidarAhorro()
    {
        var valido = !PrepararCuentaAhorro || ProductoAhorro is { Activo: true };
        ErrorProductosAhorro = valido ? null : "Seleccione un producto de ahorro activo antes de continuar.";
        return valido;
    }
    [ObservableProperty] private bool _cargandoProductosAhorro;
    [RelayCommand]
    private Task ReintentarProductosAhorroAsync() => CargarProductosAhorroAsync(TokenVida);
    private async Task CargarProductosAhorroAsync(CancellationToken ct)
    {
        if (CargandoProductosAhorro) return;
        CargandoProductosAhorro = true;
        ErrorProductosAhorro = null;
        try
        {
            var r = await _mediador.Send(new ListarProductosAhorro(SoloActivos: true), ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso) { ErrorProductosAhorro = "No se pudieron consultar los productos. Pulse Reintentar o desmarque la opción."; return; }
            ProductosAhorro.Clear();
            foreach (var p in r.Valor) if (p.Activo && p.Tipo != "PlazoFijo") ProductosAhorro.Add(p);
            if (ProductosAhorro.Count == 0) ErrorProductosAhorro = "No hay productos de ahorro disponibles.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ErrorProductosAhorro = "No se pudieron consultar los productos de ahorro."; _navigationStore.MostrarErrorInesperado(ex); }
        finally { CargandoProductosAhorro = false; }
    }
}
