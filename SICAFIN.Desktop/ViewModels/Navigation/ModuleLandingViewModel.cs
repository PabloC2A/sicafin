using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;

namespace SICAFIN.Desktop.ViewModels.Navigation;

/// <summary>
/// Enlace de un landing de módulo: título, descripción, icono y ruta destino.
/// </summary>
public sealed record LandingLink(string Titulo, string Descripcion, MaterialIconKind Icono, string RouteKey);

/// <summary>
/// Grupo de enlaces dentro de un landing (ej. Ahorros/Aportes/DPF en Captaciones).
/// </summary>
public sealed record LandingGroup(string Titulo, ObservableCollection<LandingLink> Links);

/// <summary>
/// Base de las portadas por módulo (estilo Accounting de Mifos):
/// título + grupos de accesos. Solo navega a rutas registradas.
/// </summary>
public partial class ModuleLandingViewModel : ViewModelBase
{
    protected NavigationStore? Store { get; private set; }

    public string Titulo { get; protected set; } = string.Empty;
    public string Subtitulo { get; protected set; } = string.Empty;
    public ObservableCollection<LandingGroup> Grupos { get; } = [];

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        Store = navigationStore;
    }

    protected void AgregarGrupo(string titulo, params LandingLink[] links)
    {
        Grupos.Add(new LandingGroup(titulo, new ObservableCollection<LandingLink>(links)));
    }

    [RelayCommand]
    private void Navegar(string routeKey)
    {
        Store?.SolicitarNavegacion(routeKey);
    }
}
