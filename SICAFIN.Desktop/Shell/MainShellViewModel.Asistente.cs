using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellViewModel
{
    public SICAFIN.Desktop.Services.GuideProgressService GuideProgress { get; }

    public bool PuedeAbrirGuia(string ruta) => PermisosPorRuta.PuedeNavegar(ruta, _sesion.Tiene);

    [ObservableProperty] private bool _asistenteAbierto;
    [RelayCommand] private void AbrirAsistente() => AsistenteAbierto = true;
}
