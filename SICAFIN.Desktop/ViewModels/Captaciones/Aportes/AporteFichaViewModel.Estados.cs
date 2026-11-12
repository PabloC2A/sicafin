using System.ComponentModel;
namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
public partial class AporteFichaViewModel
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
        }
    }
}
