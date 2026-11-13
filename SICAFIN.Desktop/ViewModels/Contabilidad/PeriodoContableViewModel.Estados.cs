using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
namespace SICAFIN.Desktop.ViewModels.Contabilidad;
public sealed partial class PeriodoContableViewModel
{
    [ObservableProperty] private string? _errorSucursales;
    public bool HayErrorSucursales => !string.IsNullOrWhiteSpace(ErrorSucursales);
    public bool MostrarSinSucursales => !IsBusy && !HayErrorSucursales && Sucursales.Count == 0;
    public bool PuedeEditarSucursal => !IsBusy && !HayErrorSucursales && Sucursales.Count > 0;
    public string PeriodoSeleccionadoTexto => $"Período seleccionado: {Anio}-{Mes:D2}";
    [RelayCommand] private Task ActualizarSucursalesAsync(CancellationToken ct) => CargarSucursalesAsync(ct);
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorSucursales) or nameof(Anio) or nameof(Mes)) NotificarEstadoSucursal();
    }
    private void NotificarEstadoSucursal()
    {
        OnPropertyChanged(nameof(PuedeGestionar));
        CerrarAgenciaCommand.NotifyCanExecuteChanged(); CerrarPeriodoCommand.NotifyCanExecuteChanged(); AbrirPeriodoCommand.NotifyCanExecuteChanged();
        foreach (var name in new[] { nameof(HayErrorSucursales), nameof(MostrarSinSucursales), nameof(PuedeEditarSucursal), nameof(PeriodoSeleccionadoTexto) }) OnPropertyChanged(name);
    }
}
