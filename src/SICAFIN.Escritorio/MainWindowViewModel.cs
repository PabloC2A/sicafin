using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Controles.Primitivos;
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
    private readonly PantallaEscrituraViewModel[] _pantallasDeCaptura = [];
    private int _liberado;
    private string? _mensajeEstadoCanal;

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
        _pantallasDeCaptura = _todasLasPantallas.OfType<PantallaEscrituraViewModel>().ToArray();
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

        foreach (var pantalla in _pantallasDeCaptura)
        {
            pantalla.ErrorSesion += ManejarErrorSesion;
        }

        _canal = canal;
        _canal.EstadoCambiado += ActualizarEstadoCanal;
        AplicarEstado(_canal.ObtenerEstadoActual());
    }

    /// <summary>Pantallas autorizadas visibles para navegación según estado de autenticación y permisos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos))]
    [NotifyPropertyChangedFor(nameof(PantallasBarraLateral), nameof(TienePantallasBarraLateral))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuInstitucion), nameof(TieneMenuInstitucion))]
    [NotifyPropertyChangedFor(nameof(PantallasMenuContabilidad), nameof(TieneMenuContabilidad))]
    [NotifyPropertyChangedFor(nameof(PantallasAdminSeguridad), nameof(PantallasAdminOrganizacion), nameof(PantallasAdminCatalogos), nameof(PantallasAdminProductos), nameof(TieneMenuAdministracion))]
    public partial IReadOnlyList<IPantalla> Pantallas { get; set; } = [];

    /// <summary>Contador incremental que notifica cambios de menú al actualizar pantallas autorizadas.</summary>
    [ObservableProperty]
    public partial int VersionMenu { get; private set; }

    partial void OnPantallasChanged(IReadOnlyList<IPantalla> value) => VersionMenu++;

    /// <summary>Pantallas operativas mostradas en el menú principal de la barra lateral.</summary>
    public IReadOnlyList<IPantalla> PantallasBarraLateral =>
        [.. Pantallas.Where(EsPantallaOperativaLateral)];

    /// <summary>Indica si existen pantallas operativas para mostrar el encabezado del menú lateral.</summary>
    public bool TienePantallasBarraLateral => PantallasBarraLateral.Count > 0;

    /// <summary>Pantallas operativas accesibles bajo el menú desplegable Institución.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuInstitucion =>
        [.. Pantallas.Where(p => p is PantallaSociosViewModel or PantallaConsentimientoViewModel)];

    /// <summary>Indica si el menú Institución de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuInstitucion => PantallasMenuInstitucion.Count > 0;

    /// <summary>Indica si la pantalla activa pertenece al módulo Institución.</summary>
    public bool EsModuloInstitucion =>
        PantallaActiva is { } activa && PantallasMenuInstitucion.Contains(activa);

    /// <summary>Pantallas del módulo Contabilidad accesibles desde la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasMenuContabilidad =>
        [.. Pantallas.Where(p => p is PantallaContabilidadViewModel)];

    /// <summary>Indica si el menú Contabilidad de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuContabilidad => PantallasMenuContabilidad.Count > 0;

    /// <summary>Indica si la pantalla activa pertenece al módulo Contabilidad.</summary>
    public bool EsModuloContabilidad =>
        PantallaActiva is { } activa && PantallasMenuContabilidad.Contains(activa);

    /// <summary>Pantallas de seguridad agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminSeguridad =>
        [.. Pantallas.Where(p => p is PantallaUsuariosViewModel or PantallaCrearRolViewModel or PantallaSuplenciaViewModel)];

    /// <summary>Pantallas de organización agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminOrganizacion =>
        [.. Pantallas.Where(p => p is PantallaInstitucionViewModel)];

    /// <summary>Pantallas de catálogos externos agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminCatalogos =>
        [.. Pantallas.Where(p => p is PantallaCatalogosExternosViewModel or PantallaCargarCatalogoViewModel or PantallaConsultarTraduccionViewModel)];

    /// <summary>Pantallas de normas y productos agrupadas bajo Administración en la barra superior.</summary>
    public IReadOnlyList<IPantalla> PantallasAdminProductos =>
        [.. Pantallas.Where(p => p is PantallaNormativaViewModel)];

    /// <summary>Indica si el menú Administración de la barra superior tiene accesos autorizados.</summary>
    public bool TieneMenuAdministracion =>
        PantallasAdminSeguridad.Count > 0
        || PantallasAdminOrganizacion.Count > 0
        || PantallasAdminCatalogos.Count > 0
        || PantallasAdminProductos.Count > 0;

    /// <summary>Indica si la pantalla activa pertenece al módulo Administración.</summary>
    public bool EsModuloAdministracion =>
        PantallaActiva is { } activa
        && (PantallasAdminSeguridad.Contains(activa)
            || PantallasAdminOrganizacion.Contains(activa)
            || PantallasAdminCatalogos.Contains(activa)
            || PantallasAdminProductos.Contains(activa));

    private static bool EsPantallaOperativaLateral(IPantalla pantalla) =>
        pantalla is not (PantallaAdministracionViewModel
            or PantallaUsuariosViewModel
            or PantallaCrearRolViewModel
            or PantallaSuplenciaViewModel
            or PantallaInstitucionViewModel
            or PantallaCatalogosExternosViewModel
            or PantallaCargarCatalogoViewModel
            or PantallaConsultarTraduccionViewModel
            or PantallaContabilidadViewModel
            or PantallaNormativaViewModel);

    /// <summary>Indica si el usuario ya completó el inicio de sesión vigente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos), nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    [NotifyPropertyChangedFor(nameof(PuedeVerificarCaptura), nameof(RequiereCuentaDeCaptura), nameof(MostrarBannerEstado))]
    public partial bool EstaAutenticado { get; set; }

    /// <summary>Indica si la sesión se abrió y todavía no hay pantallas disponibles para sus permisos.</summary>
    public bool MostrarSesionSinModulos => EstaAutenticado && Pantallas.Count == 0;

    /// <summary>Nombre del usuario autenticado actualmente, o <c>null</c> sin sesión.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    public partial string? UsuarioAutenticado { get; set; }

    /// <summary>Título de la ventana.</summary>
    [ObservableProperty]
    public partial string Titulo { get; set; } = "SICAFIN";

    /// <summary>Pantalla actualmente desplegada en la región de contenido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContenidoHabilitado), nameof(TituloPantallaActiva), nameof(ModuloPantallaActiva))]
    [NotifyPropertyChangedFor(nameof(EsModuloInstitucion), nameof(EsModuloContabilidad), nameof(EsModuloAdministracion))]
    public partial IPantalla? PantallaActiva { get; set; }

    /// <summary>Estado operativo visible (por ejemplo «Verificación pendiente»).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarBannerEstado))]
    public partial string? MensajeEstado { get; set; }

    /// <summary>Indica si la región de captura está habilitada para nuevas operaciones.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContenidoHabilitado), nameof(PuedeVerificarCaptura), nameof(RequiereCuentaDeCaptura), nameof(MostrarBannerEstado))]
    public partial bool CapturaHabilitada { get; set; } = true;

    /// <summary>Indica si la barra lateral está contraída a modo compacto.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BarraLateralExpandida), nameof(AnchoBarraLateral), nameof(TextoAlternarBarraLateral), nameof(IconoAlternarBarraLateral))]
    public partial bool BarraLateralColapsada { get; set; }

    /// <summary>Indica si la barra lateral muestra los rótulos completos.</summary>
    public bool BarraLateralExpandida => !BarraLateralColapsada;

    /// <summary>Ancho visual actual de la barra lateral según su estado.</summary>
    public double AnchoBarraLateral => BarraLateralColapsada ? 76 : 260;

    /// <summary>Etiqueta accesible del botón para alternar el panel lateral.</summary>
    public string TextoAlternarBarraLateral => BarraLateralColapsada ? "Expandir menú lateral" : "Contraer menú lateral";

    /// <summary>Icono contextual para alternar la barra lateral.</summary>
    public IconoSicafin IconoAlternarBarraLateral => BarraLateralColapsada ? IconoSicafin.PanelExpandir : IconoSicafin.Menu;

    /// <summary>Inicial mostrada en el avatar del usuario autenticado o marca de respaldo.</summary>
    public string InicialUsuario => !string.IsNullOrWhiteSpace(UsuarioAutenticado)
        ? UsuarioAutenticado.Trim()[0].ToString().ToUpperInvariant()
        : "S";

    /// <summary>Nombre visible del usuario en la carcasa principal.</summary>
    public string EtiquetaUsuario => EstaAutenticado && !string.IsNullOrWhiteSpace(UsuarioAutenticado)
        ? UsuarioAutenticado
        : "Sin sesión activa";

    /// <summary>Subtítulo contextual del estado de sesión en el pie lateral.</summary>
    public string SubtituloUsuario => EstaAutenticado ? "Sesión vigente" : "Acceso al sistema";

    /// <summary>Título visible de la pantalla activa en la barra superior.</summary>
    public string TituloPantallaActiva => PantallaActiva?.Titulo ?? "SICAFIN";

    /// <summary>Nombre del módulo al que pertenece la pantalla activa.</summary>
    public string ModuloPantallaActiva => PantallaActiva?.Modulo ?? "Sistema financiero";

    /// <summary>Indica si debe mostrarse la franja operativa de estado o verificación pendiente.</summary>
    public bool MostrarBannerEstado =>
        !string.IsNullOrWhiteSpace(MensajeEstado) || PuedeVerificarCaptura || RequiereCuentaDeCaptura;

    /// <summary>Mantiene disponibles el acceso y la verificación sin habilitar nuevas capturas.</summary>
    public bool ContenidoHabilitado => CapturaHabilitada || PantallaActiva is PantallaAdministracionViewModel or PantallaEscrituraViewModel;

    /// <summary>Indica si la sesión actual puede consultar el resultado de la captura pendiente.</summary>
    public bool PuedeVerificarCaptura => EstaAutenticado && BuscarPantallaPendiente() is not null;

    /// <summary>Indica que hace falta iniciar sesión con la cuenta que realizó la captura.</summary>
    public bool RequiereCuentaDeCaptura => EstaAutenticado && !CapturaHabilitada && !PuedeVerificarCaptura;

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

        foreach (var pantalla in _pantallasDeCaptura)
        {
            pantalla.ErrorSesion -= ManejarErrorSesion;
            pantalla.Dispose();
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
    private void ReautenticarCaptura()
    {
        if (RequiereCuentaDeCaptura)
        {
            VolverAlAcceso("Inicie sesión con la cuenta que inició la operación pendiente.");
        }
    }

    [RelayCommand]
    private async Task VerificarCapturaAsync()
    {
        if (EstaAutenticado && BuscarPantallaPendiente() is { Ocupado: false } pantalla)
        {
            await pantalla.VerificarCommand.ExecuteAsync(null);
            if (EstaAutenticado)
            {
                MensajeEstado = pantalla.Mensaje;
            }
        }
    }

    private PantallaEscrituraViewModel? BuscarPantallaPendiente()
    {
        var pendiente = _canal?.ComandoPendienteId;
        return _pantallasDeCaptura.FirstOrDefault(pantalla => pantalla.PuedeVerificar(pendiente));
    }

    private void VolverAlAcceso(string mensaje)
    {
        _canal?.EstablecerSesion(null);
        EjecutarEnHiloUi(() =>
        {
            foreach (var pantalla in _pantallasDeCaptura)
            {
                pantalla.CambiarUsuario(null);
            }

            EstaAutenticado = false;
            UsuarioAutenticado = null;
            Pantallas = _pantallaLogin is not null ? [_pantallaLogin] : [];
            PantallaActiva = _pantallaLogin;
            MensajeEstado = mensaje;
        });
    }

    /// <summary>Alterna entre barra lateral expandida y compacta.</summary>
    [RelayCommand]
    private void AlternarBarraLateral() => BarraLateralColapsada = !BarraLateralColapsada;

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
        var esRepresentante = sesion.Roles.Contains("REPRESENTANTE_LEGAL", StringComparer.Ordinal);
        var pantallasAutorizadas = _todasLasPantallas
            .Where(p => p switch
            {
                PantallaAdministracionViewModel => false,
                PantallaCrearRolViewModel or PantallaUsuariosViewModel =>
                    esAdministrador || (!esAuditor && p.Permisos.Any(permisosUsuario.Contains)),
                PantallaSuplenciaViewModel => esRepresentante || esAdministrador,
                _ => (p is not PantallaEscrituraViewModel { RolRequerido: { } rol }
                      || sesion.Roles.Contains(rol, StringComparer.Ordinal))
                    && (p.Permisos.Count == 0 || p.Permisos.Any(permisosUsuario.Contains)),
            })
            .ToArray();

        EjecutarEnHiloUi(() =>
        {
            foreach (var pantalla in _pantallasDeCaptura)
            {
                pantalla.CambiarUsuario(sesion.UsuarioId);
                if (pantalla is PantallaSuplenciaViewModel suplencia)
                {
                    suplencia.EstablecerAutorizacion(esRepresentante, esAdministrador);
                }
            }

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
        if (estado.MensajeEstado is not null || string.Equals(MensajeEstado, _mensajeEstadoCanal, StringComparison.Ordinal))
        {
            MensajeEstado = estado.MensajeEstado;
        }

        _mensajeEstadoCanal = estado.MensajeEstado;
        CapturaHabilitada = estado.PuedeIniciarNuevaCaptura;
    }
}
