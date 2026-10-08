using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Routes;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioEditarViewModel
{
    [RelayCommand]
    private void NavegarRuta(string? nivel)
    {
        if (nivel == "Inicio") _navigationStore.SolicitarNavegacion(Rutas.Dashboard);
        else if (nivel == "Socios") _navigationStore.IrASocios();
        else if (nivel == "Ficha" && SocioId.HasValue) _navigationStore.IrAFichaSocio(SocioId.Value);
    }
}
