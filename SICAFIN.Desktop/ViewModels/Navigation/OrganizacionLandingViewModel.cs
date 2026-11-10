using Material.Icons;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
namespace SICAFIN.Desktop.ViewModels.Navigation;
public sealed class OrganizacionLandingViewModel : ModuleLandingViewModel
{
    public OrganizacionLandingViewModel(NavigationStore store, SesionActual session) : base(store, session)
    {
        Titulo = "Organización"; Subtitulo = "Seleccione una opción para abrir su listado";
        LandingLink[] links = [new("Sucursales", "", MaterialIconKind.OfficeBuildingOutline, "Sucursales"),new("Personal", "", MaterialIconKind.AccountTieOutline, "Personal"),new("Equipos de caja", "", MaterialIconKind.DesktopClassic, "TerminalesCaja")];
        AgregarGrupo("Opciones", links);
    }
}
