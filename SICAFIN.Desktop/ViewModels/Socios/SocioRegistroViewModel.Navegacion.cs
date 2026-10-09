using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Routes;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioRegistroViewModel
{
    [RelayCommand]
    private void NavegarRuta(string? nivel)
    {
        if (nivel == "Inicio") _navigationStore.SolicitarNavegacion(Rutas.Inicio);
        else if (nivel == "Socios") _navigationStore.IrASocios();
    }
}
