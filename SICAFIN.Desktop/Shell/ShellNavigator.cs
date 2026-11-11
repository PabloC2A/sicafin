using System.Collections.Generic;
using System;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Presentation.Validation;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Motor de ruteo del Shell: tabla de rutas, fábricas de pantalla y
/// sincronización con el sidebar. MainShellViewModel conserva el cromo
/// (módulo activo, notificaciones, sidebar, dispose) y delega aquí la
/// navegación. Dividido en partials: Rutas (tabla + módulos) y
/// Fabricas (creación de pantallas).
/// </summary>
public sealed partial class ShellNavigator
{
    private readonly NavigationStore _navigationStore;
    private readonly SidebarViewModel _sidebar;
    private readonly IViewModelFactory _viewModelFactory;
    private string _userName;
    private string _userRole;
    private readonly Func<string, bool> _tienePermiso;

    /// <summary>
    /// Registro de rutas: cada routeKey se asocia a una fábrica de ViewModel.
    /// Poblado por RegistrarRutas() (ver ShellNavigator.Rutas.cs).
    /// </summary>
    private readonly Dictionary<string, Func<ObservableViewModel>> _routeFactories = new(StringComparer.Ordinal);
    private object? _parametroNavegacion;

    public ShellNavigator(
        NavigationStore navigationStore,
        SidebarViewModel sidebar,
        IViewModelFactory viewModelFactory,
        string userName,
        string userRole,
        Func<string, bool> tienePermiso)
    {
        _navigationStore = navigationStore ?? throw new ArgumentNullException(nameof(navigationStore));
        _sidebar = sidebar ?? throw new ArgumentNullException(nameof(sidebar));
        _viewModelFactory = viewModelFactory ?? throw new ArgumentNullException(nameof(viewModelFactory));
        _userName = userName;
        _userRole = userRole;
        _tienePermiso = tienePermiso ?? throw new ArgumentNullException(nameof(tienePermiso));

        RegistrarRutas();
    }

    internal void ActualizarIdentidad(string userName, string userRole)
    {
        _userName = userName;
        _userRole = userRole;
    }

    /// <summary>
    /// Módulo de topbar de la ruta (nulo si no pertenece a ninguno).
    /// Lectura pública de la tabla ruta→módulo (ver ShellNavigator.Rutas.cs).
    /// </summary>
    public static string? ModuloDe(string routeKey)
        => ModulosPorRuta.TryGetValue(routeKey, out var modulo) ? modulo : null;

    /// <summary>
    /// Indica si la ruta está registrada (tiene fábrica de pantalla).
    /// </summary>
    public bool ExisteRuta(string routeKey)
        => _routeFactories.ContainsKey(routeKey);

    /// <summary>
    /// Navega a la ruta indicada con el parámetro dado. Devuelve true si la
    /// ruta existe; <paramref name="modulo"/> es el módulo de topbar de la
    /// ruta (nulo si no pertenece a ninguno o la ruta no existe).
    /// Una ruta sin permiso en la sesión no navega: se informa y se conserva la pantalla actual.
    /// </summary>
    public bool NavegarA(string routeKey, object? parametro, out string? modulo)
    {
        _parametroNavegacion = parametro;
        try
        {
            if (!_routeFactories.TryGetValue(routeKey, out var factory))
            {
                modulo = null;
                _navigationStore.MostrarError("La sección solicitada no existe. Seleccione una opción del menú.", "Navegación no disponible");
                return false;
            }

            if (!PermisosPorRuta.PuedeNavegar(routeKey, _tienePermiso))
            {
                modulo = null;
                _navigationStore.MostrarError(
                    "Su usuario no tiene permiso para acceder a esta sección.", "Acceso restringido");
                return false;
            }

            _navigationStore.CurrentViewModel = factory();
            _sidebar.SelectItem(routeKey);
            modulo = ModuloDe(routeKey);
            return true;
        }
        finally
        {
            _parametroNavegacion = null;
        }
    }
}
