using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Contabilidad;
public sealed partial class PlanCuentasViewModel
{
    [ObservableProperty] private string? _errorCuentas;
    [ObservableProperty] private string? _errorMapeosMedios;
    [ObservableProperty] private string? _errorMediosPago;
    public bool HayErrorCuentas => !string.IsNullOrWhiteSpace(ErrorCuentas);
    public bool HayErrorMedios => !string.IsNullOrWhiteSpace(ErrorMapeosMedios) || !string.IsNullOrWhiteSpace(ErrorMediosPago);
    public string? ErrorMediosTexto => ErrorMapeosMedios ?? ErrorMediosPago;
    public bool MostrarSinCuentas => !IsBusy && !HayErrorCuentas && PaginadorCuentas.Vacio;
    public bool MostrarSinMapeosMedios => !IsBusy && !HayErrorMedios && MapeosMedios.Count == 0;
    public bool MostrarSinMediosPago => !IsBusy && !HayErrorMedios && MediosPago.Count == 0;
    public bool PuedeEditarCuentas => !IsBusy && !HayErrorCuentas && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar);
    public bool PuedeEditarMedios => !IsBusy && !HayErrorMedios && MediosPago.Count > 0 && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar);
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCuentas) or nameof(ErrorMapeosMedios) or nameof(ErrorMediosPago) or nameof(SearchText)) NotificarEstadosCatalogos();
    }
    private void NotificarEstadosCatalogos()
    {
        CrearCuentaCommand.NotifyCanExecuteChanged(); CrearMapeoMedioCommand.NotifyCanExecuteChanged(); GuardarEdicionCuentaCommand.NotifyCanExecuteChanged();
        GuardarActividadCommand.NotifyCanExecuteChanged(); EditarActividadCommand.NotifyCanExecuteChanged(); EliminarActividadCommand.NotifyCanExecuteChanged();
        DesactivarCuentaCommand.NotifyCanExecuteChanged(); ReactivarCuentaCommand.NotifyCanExecuteChanged();
        foreach (var name in new[] { nameof(HayErrorCuentas), nameof(HayErrorMedios), nameof(ErrorMediosTexto), nameof(MostrarSinCuentas), nameof(MostrarSinMapeosMedios), nameof(MostrarSinMediosPago), nameof(PuedeEditarCuentas), nameof(PuedeEditarMedios) }) OnPropertyChanged(name);
    }
}
