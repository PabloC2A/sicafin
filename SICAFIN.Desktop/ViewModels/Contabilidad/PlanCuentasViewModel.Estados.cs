using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Contabilidad;
public sealed partial class PlanCuentasViewModel
{
    [ObservableProperty] private string? _errorCuentas;
    [ObservableProperty] private string? _errorEquivalencias;
    [ObservableProperty] private string? _errorMapeosMedios;
    [ObservableProperty] private string? _errorMediosPago;
    public bool HayErrorCuentas => !string.IsNullOrWhiteSpace(ErrorCuentas);
    public bool HayErrorEquivalencias => !string.IsNullOrWhiteSpace(ErrorEquivalencias);
    public bool HayErrorMedios => !string.IsNullOrWhiteSpace(ErrorMapeosMedios) || !string.IsNullOrWhiteSpace(ErrorMediosPago);
    public string? ErrorMediosTexto => ErrorMapeosMedios ?? ErrorMediosPago;
    public bool MostrarSinCuentas => !IsBusy && !HayErrorCuentas && PaginadorCuentas.Vacio;
    public bool MostrarSinEquivalencias => !IsBusy && !HayErrorEquivalencias && Mapeos.Count == 0;
    public bool MostrarSinMapeosMedios => !IsBusy && !HayErrorMedios && MapeosMedios.Count == 0;
    public bool MostrarSinMediosPago => !IsBusy && !HayErrorMedios && MediosPago.Count == 0;
    public bool PuedeEditarCuentas => !IsBusy && !HayErrorCuentas;
    public bool PuedeEditarEquivalencias => !IsBusy && !HayErrorEquivalencias;
    public bool PuedeEditarMedios => !IsBusy && !HayErrorMedios && MediosPago.Count > 0;
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCuentas) or nameof(ErrorEquivalencias) or nameof(ErrorMapeosMedios) or nameof(ErrorMediosPago) or nameof(SearchText)) NotificarEstadosCatalogos();
    }
    private void NotificarEstadosCatalogos()
    {
        foreach (var name in new[] { nameof(HayErrorCuentas), nameof(HayErrorEquivalencias), nameof(HayErrorMedios), nameof(ErrorMediosTexto), nameof(MostrarSinCuentas), nameof(MostrarSinEquivalencias), nameof(MostrarSinMapeosMedios), nameof(MostrarSinMediosPago), nameof(PuedeEditarCuentas), nameof(PuedeEditarEquivalencias), nameof(PuedeEditarMedios) }) OnPropertyChanged(name);
    }
}
