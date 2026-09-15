using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Respaldo;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones;
using SICAFIN.Desktop.ViewModels.Clientes;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Seguridad;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Shell de ventanilla: puerta de login + menú por permisos + contenido actual.
/// Patrón Host: MainWindow solo hospeda, el estado vive en sesión y navegación.
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly SesionActual _sesion;
    private readonly Navegacion _navegacion;
    private readonly IServiceProvider _servicios;

    [ObservableProperty]
    private ViewModelBase _actual;

    [ObservableProperty]
    private string? _aviso;

    public SesionActual Sesion => _sesion;

    public bool PuedeAdministrar =>
        _sesion.Tiene("admin.usuarios") || _sesion.Tiene("admin.roles");

    public MainWindowViewModel(SesionActual sesion, Navegacion navegacion, IServiceProvider servicios)
    {
        _sesion = sesion;
        _navegacion = navegacion;
        _servicios = servicios;
        _actual = _navegacion.Crear<LoginViewModel>();
        _sesion.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SesionActual.Sesion))
            {
                Actual = _sesion.Autenticado
                    ? _navegacion.Crear<DashboardViewModel>()
                    : _navegacion.Crear<LoginViewModel>();
                OnPropertyChanged(nameof(PuedeAdministrar));
            }
        };
    }

    // Diseño.
    public MainWindowViewModel() : this(new SesionActual(), null!, null!) => Actual = new LoginViewModel();

    public bool PuedeVer(string permiso) => _sesion.Tiene(permiso);

    [RelayCommand]
    private void Ir(string destino)
    {
        Aviso = null;
        Actual = destino switch
        {
            "Tablero" => _navegacion.Crear<DashboardViewModel>(),
            "Ventanilla" => _navegacion.Crear<TurnoViewModel>(),
            "Clientes" or "Socios" => _navegacion.Crear<ClientesViewModel>(),
            "Colocaciones" => _navegacion.Crear<CreditosViewModel>(),
            "Captaciones" => _navegacion.Crear<AhorrosViewModel>(),
            "Aportes" => _navegacion.Crear<AportesViewModel>(),
            "Contabilidad" => _navegacion.Crear<ContabilidadViewModel>(),
            "Seguridad" => _navegacion.Crear<SeguridadViewModel>(),
            _ => _navegacion.Crear<DashboardViewModel>()
        };
        OnPropertyChanged(nameof(Actual));
    }

    [RelayCommand]
    private async Task RespaldarAsync(CancellationToken ct)
    {
        Aviso = null;
        try
        {
            var respaldo = (IServicioRespaldo)_servicios.GetService(
                typeof(IServicioRespaldo))!;
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "respaldos");
            Aviso = await respaldo.CrearAsync(dir, ct);
        }
        catch (Exception ex) { Aviso = $"Respaldo falló: {ex.Message}"; }
    }

    [RelayCommand]
    private void Salir() => _sesion.Cerrar();
}
