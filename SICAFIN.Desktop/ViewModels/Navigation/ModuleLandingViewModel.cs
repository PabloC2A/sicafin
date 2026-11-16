using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;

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
public abstract partial class ModuleLandingViewModel : ViewModelBase
{
    protected NavigationStore Store { get; }
    private readonly SesionActual? _sesion;

    public string Titulo { get; protected set; } = string.Empty;
    public string Subtitulo { get; protected set; } = string.Empty;
    public ObservableCollection<LandingGroup> Grupos { get; } = [];

    public IEnumerable<LandingLink> Enlaces => Grupos.SelectMany(g => g.Links);
    public string Breadcrumb => Titulo is "Organización" or "Sistema" or "Productos" ? "Inicio › Administración › " + Titulo : "Inicio › " + Titulo;

    [RelayCommand]
    private void NavegarRuta(string text)
    {
        if (!TokenVida.IsCancellationRequested) Store.SolicitarNavegacion(text == "Inicio" ? Rutas.Inicio : Rutas.Administracion);
    }

    protected ModuleLandingViewModel(NavigationStore navigationStore, SesionActual? sesion = null)
    {
        Store = navigationStore;
        _sesion = sesion;
    }

    protected void AgregarGrupo(string titulo, params LandingLink[] links)
    {
        var visibles = _sesion is null
            ? links
            : links.Where(link => PermisosPorRuta.PuedeNavegar(link.RouteKey, _sesion.Tiene)).ToArray();
        if (visibles.Length > 0)
            Grupos.Add(new LandingGroup(titulo, new ObservableCollection<LandingLink>(visibles)));
    }

    [RelayCommand]
    private void Navegar(string routeKey)
    {
        if (TokenVida.IsCancellationRequested) return;
        if (_sesion is not null && !PermisosPorRuta.PuedeNavegar(routeKey, _sesion.Tiene)) return;
        Store.SolicitarNavegacion(routeKey);
    }
}
