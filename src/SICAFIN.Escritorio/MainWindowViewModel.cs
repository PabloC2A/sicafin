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

        Institucion = _todasLasPantallas.OfType<PantallaInstitucionViewModel>().FirstOrDefault();
        if (Institucion is not null)
        {
            Institucion.ErrorSesion += ManejarErrorSesion;
        }

        _canal = canal;
        _canal.EstadoCambiado += ActualizarEstadoCanal;
        AplicarEstado(_canal.ObtenerEstadoActual());
    }

    /// <summary>Pantalla institucional que conserva la verificación durante un cambio de sesión.</summary>
    public PantallaInstitucionViewModel? Institucion { get; }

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
    [NotifyPropertyChangedFor(nameof(ContenidoHabilitado))]
    public partial IPantalla? PantallaActiva { get; set; }

    /// <summary>Estado operativo visible (por ejemplo «Verificación pendiente»).</summary>
    [ObservableProperty]
    public partial string? MensajeEstado { get; set; }

    /// <summary>Indica si la región de captura está habilitada para nuevas operaciones.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContenidoHabilitado))]
    public partial bool CapturaHabilitada { get; set; } = true;

    /// <summary>Mantiene disponibles el acceso y la vista institucional durante una verificación.</summary>
    public bool ContenidoHabilitado => CapturaHabilitada || PantallaActiva is PantallaAdministracionViewModel or PantallaInstitucionViewModel;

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

        if (Institucion is not null)
        {
            Institucion.ErrorSesion -= ManejarErrorSesion;
            Institucion.Dispose();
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

        VolverAlAcceso("Su sesión expiró o dejó de ser válida; inicie sesión nuevamente.");
    }

    [RelayCommand]
    private async Task VerificarInstitucionAsync()
    {
        if (Institucion is { PuedeVerificar: true } institucion)
        {
            await institucion.VerificarCommand.ExecuteAsync(null);
            if (EstaAutenticado && institucion.Mensaje is not null)
            {
                MensajeEstado = institucion.Mensaje;
            }
        }
    }

    [RelayCommand]
    private void ReautenticarInstitucion()
    {
        if (Institucion is { RequiereOtraCuenta: true })
        {
            VolverAlAcceso("Inicie sesión con la cuenta que inició la operación pendiente.");
        }
    }

    private void VolverAlAcceso(string mensaje)
    {
        _canal?.EstablecerSesion(null);
        EjecutarEnHiloUi(() =>
        {
            Institucion?.CambiarUsuario(null);
            EstaAutenticado = false;
            UsuarioAutenticado = null;
            Pantallas = _pantallaLogin is not null ? [_pantallaLogin] : [];
            PantallaActiva = _pantallaLogin;
            MensajeEstado = mensaje;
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
        var esAdministrador = sesion.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal);
        var esAuditor = sesion.Roles.Contains("AUDITOR", StringComparer.Ordinal);
        var pantallasAutorizadas = _todasLasPantallas
            .Where(p => p switch
            {
                PantallaAdministracionViewModel => false,
                PantallaInstitucionViewModel => esAdministrador || (!esAuditor && p.Permisos.Any(permisosUsuario.Contains)),
                _ => p.Permisos.Count == 0 || p.Permisos.Any(permisosUsuario.Contains),
            })
            .ToArray();

        EjecutarEnHiloUi(() =>
        {
            Institucion?.CambiarUsuario(sesion.UsuarioId);
            EstaAutenticado = true;
            UsuarioAutenticado = sesion.NombreUsuario;
            MensajeEstado = _canal?.ObtenerEstadoActual().MensajeEstado;
            Pantallas = pantallasAutorizadas;
            PantallaActiva = pantallasAutorizadas.FirstOrDefault();
        });
    }

    partial void OnPantallaActivaChanged(IPantalla? value)
    {
        if (EstaAutenticado && CapturaHabilitada && value is PantallaInstitucionViewModel { Consultado: false, Ocupado: false } institucion
            && institucion.ConsultarCommand.CanExecute(null))
        {
            institucion.ConsultarCommand.Execute(null);
        }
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
