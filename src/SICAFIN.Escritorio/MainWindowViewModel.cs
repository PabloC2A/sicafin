using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

/// <summary>
/// Estado de la ventana principal: menú del catálogo, pantalla activa y estado de captura; sin
/// lógica de negocio (U-00 CA-6, U-01 CA-12, CA-13, SCRUM-31).
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly CanalServicio? _canal;
    private readonly IReadOnlyList<IPantalla> _todasLasPantallas = [];
    private readonly PantallaAdministracionViewModel? _pantallaLogin;
    private int _liberado;

    /// <summary>Constructor sin argumentos para compatibilidad de pruebas visuales de arranque.</summary>
    public MainWindowViewModel()
    {
        Pantallas = [];
    }

    /// <summary>Inicializa el modelo principal con el catálogo de pantallas y el canal gRPC.</summary>
    public MainWindowViewModel(CatalogoPantallas catalogo, CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(canal);

        _todasLasPantallas = catalogo.Pantallas;
        _pantallaLogin = _todasLasPantallas.OfType<PantallaAdministracionViewModel>().FirstOrDefault();
        if (_pantallaLogin is not null)
        {
            _pantallaLogin.SesionIniciada += AlIniciarSesion;
            Pantallas = [_pantallaLogin];
            PantallaActiva = _pantallaLogin;
        }
        else
        {
            Pantallas = _todasLasPantallas;
        }

        _canal = canal;
        _canal.EstadoCambiado += ActualizarEstadoCanal;
        AplicarEstado(_canal.ObtenerEstadoActual());
    }

    /// <summary>Pantallas visibles para el menú lateral según estado de autenticación y permisos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos))]
    public partial IReadOnlyList<IPantalla> Pantallas { get; set; } = [];

    /// <summary>Indica si el usuario ya completó el inicio de sesión vigente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos))]
    public partial bool EstaAutenticado { get; set; }

    /// <summary>Indica si la sesión se abrió y todavía no hay pantallas disponibles para sus permisos.</summary>
    public bool MostrarSesionSinModulos => EstaAutenticado && Pantallas.Count == 0;

    /// <summary>Nombre del usuario autenticado actualmente, o <c>null</c> sin sesión.</summary>
    [ObservableProperty]
    public partial string? UsuarioAutenticado { get; set; }

    /// <summary>Título de la ventana.</summary>
    [ObservableProperty]
    public partial string Titulo { get; set; } = "SICAFIN";

    /// <summary>Pantalla actualmente desplegada en la región de contenido.</summary>
    [ObservableProperty]
    public partial IPantalla? PantallaActiva { get; set; }

    /// <summary>Estado operativo visible (por ejemplo «Verificación pendiente»).</summary>
    [ObservableProperty]
    public partial string? MensajeEstado { get; set; }

    /// <summary>Indica si la región de captura está habilitada para nuevas operaciones.</summary>
    [ObservableProperty]
    public partial bool CapturaHabilitada { get; set; } = true;

    /// <summary>Desuscribe los eventos del canal para evitar fugas y actualizaciones tras el cierre.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        if (_pantallaLogin is not null)
        {
            _pantallaLogin.SesionIniciada -= AlIniciarSesion;
        }

        if (_canal is not null)
        {
            _canal.EstadoCambiado -= ActualizarEstadoCanal;
        }
    }

    /// <summary>
    /// Retorna inmediatamente al inicio de sesión cuando el servicio responde <c>E-SEG-SESION</c> o
    /// <c>E-SEG-SESION-VENCIDA</c> (SCRUM-31 CA-3).
    /// </summary>
    public void ManejarErrorSesion(string? codigoError)
    {
        if (!string.Equals(codigoError, "E-SEG-SESION", StringComparison.Ordinal)
            && !string.Equals(codigoError, "E-SEG-SESION-VENCIDA", StringComparison.Ordinal))
        {
            return;
        }

        _canal?.EstablecerSesion(null);
        EjecutarEnHiloUi(() =>
        {
            EstaAutenticado = false;
            UsuarioAutenticado = null;
            Pantallas = _pantallaLogin is not null ? [_pantallaLogin] : [];
            PantallaActiva = _pantallaLogin;
            MensajeEstado = "Su sesión expiró o dejó de ser válida; inicie sesión nuevamente.";
        });
    }

    /// <summary>Activa la pantalla seleccionada en la región de contenido.</summary>
    [RelayCommand]
    private void AbrirPantalla(IPantalla? pantalla)
    {
        if (pantalla is not null)
        {
            PantallaActiva = pantalla;
        }
    }

    private void AlIniciarSesion(ResultadoInicioSesionCliente sesion)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _canal?.EstablecerSesion(sesion.TokenSesion);
        var permisosUsuario = new HashSet<string>(sesion.Permisos, StringComparer.Ordinal);
        var pantallasAutorizadas = _todasLasPantallas
            .Where(p => p is not PantallaAdministracionViewModel
                        && (p.Permisos.Count == 0 || p.Permisos.Any(permiso => permisosUsuario.Contains(permiso))))
            .ToArray();

        EjecutarEnHiloUi(() =>
        {
            EstaAutenticado = true;
            UsuarioAutenticado = sesion.NombreUsuario;
            MensajeEstado = _canal?.ObtenerEstadoActual().MensajeEstado;
            Pantallas = pantallasAutorizadas;
            PantallaActiva = pantallasAutorizadas.FirstOrDefault();
        });
    }

    private void EjecutarEnHiloUi(Action accion)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            accion();
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (Volatile.Read(ref _liberado) == 0)
            {
                accion();
            }
        });
    }

    private void ActualizarEstadoCanal()
    {
        if (_canal is null || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        var estado = _canal.ObtenerEstadoActual();
        if (Dispatcher.UIThread.CheckAccess())
        {
            AplicarEstado(estado);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (Volatile.Read(ref _liberado) == 0 && _canal is not null)
            {
                AplicarEstado(_canal.ObtenerEstadoActual());
            }
        });
    }

    private void AplicarEstado(EstadoCanalServicio estado)
    {
        MensajeEstado = estado.MensajeEstado;
        CapturaHabilitada = estado.PuedeIniciarNuevaCaptura;
    }
}
