using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Creditos;
public sealed partial class CreditoCobranzaViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorCarga))]
    private string? _errorCarga;
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool PuedeEditar => Credito is not null && !IsBusy && !HayErrorCarga;
    public bool PuedeRegistrarCobro => PuedeEditar && !_requiereRecarga && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar) && Credito?.PuedeCobrarse == true;
    public bool MostrarCobroNoDisponible => Credito is not null && !IsBusy && !Credito.PuedeCobrarse;
    public bool MostrarSinCredito => Credito is null && !IsBusy && !HayErrorCarga;
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(TurnoActivo)) OnPropertyChanged(nameof(NecesitaTurno));
        if (e.PropertyName is nameof(Credito) or nameof(IsBusy) or nameof(HayErrorCarga))
        {
            OnPropertyChanged(nameof(MostrarCabeceraCredito));
            ConfirmarCobroCommand.NotifyCanExecuteChanged(); ReversarCommand.NotifyCanExecuteChanged(); ReembolsarFavorCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(MostrarSinCredito));
            OnPropertyChanged(nameof(PuedeEditar));
            OnPropertyChanged(nameof(PuedeRegistrarCobro));
            OnPropertyChanged(nameof(MostrarCobroNoDisponible));
        }
    }
}
