using System.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
public partial class AhorroFichaViewModel
{
    public bool MostrarSinCuenta => Cuenta is null && !IsBusy && !HayErrorConsulta;
    public bool HayMovimientos => Movimientos.Count > 0;
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Cuenta) or nameof(IsBusy) or nameof(HayErrorConsulta))
        {
            OnPropertyChanged(nameof(MostrarSinCuenta));
            OnPropertyChanged(nameof(PuedeOperar));
            OnPropertyChanged(nameof(PuedeTransferir));
            OnPropertyChanged(nameof(PuedeRetirar));
        }
    }
}
