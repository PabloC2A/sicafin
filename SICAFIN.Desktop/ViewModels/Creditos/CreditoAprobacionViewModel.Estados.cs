using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Creditos;
public sealed partial class CreditoAprobacionViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorCarga))]
    private string? _errorCarga;
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool PuedeEditar => Credito is not null && !IsBusy && !HayErrorCarga;
    public bool MostrarSinAcciones => PuedeEditar && !PuedeAprobar && !PuedeDesembolsar;
    public bool MostrarSinCredito => Credito is null && !IsBusy && !HayErrorCarga;
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Credito) or nameof(IsBusy) or nameof(HayErrorCarga))
        {
            OnPropertyChanged(nameof(PuedeAprobar)); OnPropertyChanged(nameof(PuedeDesembolsar));
            OnPropertyChanged(nameof(MostrarSinCredito));
            OnPropertyChanged(nameof(PuedeEditar));
            OnPropertyChanged(nameof(MostrarSinAcciones));
        }
        if (e.PropertyName is nameof(TurnoActivo))
            OnPropertyChanged(nameof(NecesitaTurnoDesembolso));
    }
}
