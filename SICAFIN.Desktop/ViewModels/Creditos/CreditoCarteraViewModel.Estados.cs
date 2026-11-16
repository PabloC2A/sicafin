using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
namespace SICAFIN.Desktop.ViewModels.Creditos;
public sealed partial class CreditoCarteraViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorCredito))]
    private string? _errorCredito;
    public bool PuedeUsarAcciones => !IsBusy && !HayErrorCredito;
    public bool HayErrorCredito => !string.IsNullOrWhiteSpace(ErrorCredito);
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorCartera))]
    private string? _errorCartera;
    public bool HayErrorCartera => !string.IsNullOrWhiteSpace(ErrorCartera);
    public bool MostrarSinResultados => !IsBusy && !HayErrorCartera && TotalItems == 0;
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(HayErrorCredito))
        { Garantes?.NotificarDisponibilidad(); Reestructura?.NotificarDisponibilidad(); GestionCredito?.NotificarDisponibilidad(); OnPropertyChanged(nameof(PuedeUsarAcciones)); }
        if (e.PropertyName is nameof(IsBusy) or nameof(HayErrorCartera) or nameof(TotalItems))
            OnPropertyChanged(nameof(MostrarSinResultados));
    }
    [RelayCommand]
    private Task ActualizarCreditoAsync(CancellationToken ct) => CargarAsync(Credito?.Id ?? _creditoSolicitado, ct);

    [RelayCommand]
    private async Task ActualizarCarteraAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(() => CargarCarteraVencidaAsync(ct), ex =>
        {
            ErrorCartera = "No se pudo actualizar la cartera. Los datos previos se conservan si existen.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Actualizando cartera...");
    }
}
