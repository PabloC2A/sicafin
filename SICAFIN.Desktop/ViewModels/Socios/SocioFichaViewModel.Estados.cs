using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioFichaViewModel
{
    [ObservableProperty] private string? _errorConsulta;
    [ObservableProperty] private string? _errorCuentas;
    [ObservableProperty] private string? _errorCargos;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    public bool MostrarSinSocio => Detalle is null && !Ocupado && !HayErrorConsulta;
    public bool PuedeUsarFicha => Detalle is not null && !Ocupado && !HayErrorConsulta;
    public bool PuedeUsarCargos => PuedeUsarFicha && string.IsNullOrWhiteSpace(ErrorCargos);
    public bool MostrarSinCuentas => !Ocupado && string.IsNullOrWhiteSpace(ErrorCuentas)
        && CuentasAhorro.Count == 0 && CuentasAporte.Count == 0 && CreditosSocio.Count == 0;
    public bool MostrarSinCargos => !Ocupado && string.IsNullOrWhiteSpace(ErrorCargos) && Cargos.Count == 0;
    private void NotificarListasFicha()
    {
        OnPropertyChanged(nameof(MostrarSinCuentas));
        OnPropertyChanged(nameof(MostrarSinCargos));
    }
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Detalle) or nameof(Ocupado) or nameof(ErrorConsulta) or nameof(ErrorCargos) or nameof(ErrorCuentas))
        {
            OnPropertyChanged(nameof(HayErrorConsulta));
            OnPropertyChanged(nameof(MostrarSinSocio));
            OnPropertyChanged(nameof(PuedeUsarFicha));
            OnPropertyChanged(nameof(PuedeUsarCargos));
            NotificarListasFicha();
        }
    }
}
