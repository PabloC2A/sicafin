using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

/// <summary>
/// Estado de la ventana principal: menú del catálogo, pantalla activa y estado de captura; sin
/// lógica de negocio.
///</summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly CanalServicio? _canal;
    private readonly IServicioApariencia _apariencia;
    private readonly bool _aparienciaPropia;
    private readonly IDespachadorUi _despachadorUi;
    private readonly TimeProvider _reloj;
    private readonly IReadOnlyList<IPantalla> _todasLasPantallas = [];
    private readonly PantallaAdministracionViewModel? _pantallaLogin;
    private readonly PantallaInicioViewModel? _pantallaInicio;
    private readonly PantallaEscrituraViewModel[] _pantallasDeCaptura = [];
    private int _liberado;
    private string? _mensajeEstadoCanal;
    private PantallaEscrituraViewModel? _pantallaObservada;
    private CancellationTokenSource? _cierreNotificacionCts;

    /// <summary>Tablero de Inicio; sus datos siempre provienen del servicio autenticado.</summary>
    public PantallaInicioViewModel? PantallaInicio => _pantallaInicio;

    /// <summary>Constructor sin argumentos para compatibilidad de pruebas visuales de arranque.</summary>
    public MainWindowViewModel()
    {
        Pantallas = [];
        _apariencia = new ServicioApariencia(rutaArchivo: null);
        _aparienciaPropia = true;
        _despachadorUi = DespachadorAvalonia.Instancia;
        _reloj = TimeProvider.System;
        AparienciaModal = new DialogoAparienciaViewModel(_apariencia, CerrarApariencia);
        InicializarObservacionCierreSesion();
    }

    /// <summary>Inicializa el modelo principal con el catálogo de pantallas y el canal gRPC.</summary>
    public MainWindowViewModel(
        CatalogoPantallas catalogo,
        CanalServicio canal,
        IServicioApariencia? apariencia = null)
        : this(catalogo, canal, apariencia, despachadorUi: null, reloj: null)
    {
    }

    internal MainWindowViewModel(
        CatalogoPantallas catalogo,
        CanalServicio canal,
        IServicioApariencia? apariencia,
        IDespachadorUi? despachadorUi,
        TimeProvider? reloj)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(canal);

        _aparienciaPropia = apariencia is null;
        _apariencia = apariencia ?? new ServicioApariencia(rutaArchivo: null);
        _despachadorUi = despachadorUi ?? canal.DespachadorUi;
        _reloj = reloj ?? canal.Reloj;
        AparienciaModal = new DialogoAparienciaViewModel(_apariencia, CerrarApariencia);

        _todasLasPantallas = catalogo.Pantallas;
        foreach (var pantalla in _todasLasPantallas.OfType<IPantallaConIntencionSocios>())
        {
            pantalla.SolicitarNavegacionSocios = NavegarSocios;
        }

        foreach (var listado in _todasLasPantallas.OfType<PantallaListadoCreditoViewModel>())
        {
            listado.SolicitarNavegacion = (destino, id) =>
            {
                if (!EstaAutenticado || SesionBloqueada || _canal?.ComandoPendienteId is not null)
                {
                    return;
                }

                if (destino == DestinoListadoCredito.CobrarCuota)
                {
                    var pantallaCobros = Pantallas.OfType<PantallaCobrosVentanillaViewModel>().FirstOrDefault();
                    if (pantallaCobros is null || !pantallaCobros.PuedeCobrarCuota)
                    {
                        return;
                    }

                    AbrirPantalla(pantallaCobros);
                    pantallaCobros.AplicarOperacionCredito(id);
                    return;
                }

                if (destino == DestinoListadoCredito.Expediente)
                {
                    var pantalla = Pantallas.OfType<PantallaSolicitudCreditoViewModel>().FirstOrDefault();
                    if (pantalla is null)
                    {
                        return;
                    }
                    AbrirPantalla(pantalla);
                    pantalla.AplicarSolicitud(id, expediente: true);
                }
                else
                {
                    var pantalla = Pantallas.OfType<PantallaComiteYDesembolsoViewModel>().FirstOrDefault();
                    if (pantalla is null)
                    {
                        return;
                    }
                    AbrirPantalla(pantalla);
                    if (destino == DestinoListadoCredito.Comite)
                    {
                        pantalla.AplicarSolicitud(id);
                    }
                    else
                    {
                        pantalla.AplicarCredito(id);
                    }
                }
            };
        }
        foreach (var apertura in _todasLasPantallas.OfType<PantallaAperturaAhorroViewModel>())
        {
            apertura.SolicitarNavegacion = NavegarCuentaAhorro;
        }

        var pantallaInicio = new PantallaInicioViewModel(canal);
        pantallaInicio.PuedeNavegarVentanilla = () =>
            Pantallas.OfType<PantallaCobrosVentanillaViewModel>().Any();
        pantallaInicio.AccionIrAVentanilla = () =>
        {
            var ventanilla = Pantallas.OfType<PantallaCobrosVentanillaViewModel>().FirstOrDefault();
            if (ventanilla is not null)
            {
                AbrirPantalla(ventanilla);
            }
        };
        _pantallaInicio = pantallaInicio;
        _pantallasDeCaptura = [.. _todasLasPantallas.OfType<PantallaEscrituraViewModel>(), pantallaInicio];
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
        _canal.ConexionPerdida += AlPerderConexion;
        _canal.SesionExpirada += ManejarErrorSesion;
        AplicarEstado(_canal.ObtenerEstadoActual());
        InicializarObservacionCierreSesion();
    }

    /// <summary>Título de la ventana.</summary>
    [ObservableProperty]
    public partial string Titulo { get; set; } = "SICAFIN";

    /// <summary>Pantalla actualmente desplegada en la región de contenido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContenidoHabilitado), nameof(TituloPantallaActiva), nameof(ModuloPantallaActiva), nameof(SuplenciaActiva), nameof(UsuariosActiva), nameof(ProductosAhorroActiva))]
    [NotifyPropertyChangedFor(nameof(EsModuloInstitucion), nameof(EsModuloContabilidad), nameof(EsModuloReportes), nameof(EsModuloAdministracion))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(TieneAccesosRapidosBarraLateral), nameof(ElementosMenuLateral), nameof(TieneElementosMenuLateral))]
    [NotifyPropertyChangedFor(nameof(CatalogosActiva))]
    [NotifyPropertyChangedFor(nameof(TiposActiva))]
    [NotifyPropertyChangedFor(nameof(ConfirmacionCreditoActiva))]
    [NotifyPropertyChangedFor(nameof(FormularioFlotanteActivo), nameof(ComandoGuiaPagina))]
    public partial IPantalla? PantallaActiva { get; set; }

    /// <summary>Pantalla de suplencias cuyo diálogo puede ocupar la ventana completa.</summary>
    public PantallaSuplenciaViewModel? SuplenciaActiva => PantallaActiva as PantallaSuplenciaViewModel;

    /// <summary>Pantalla de usuarios que presenta formularios sobre la carcasa.</summary>
    public PantallaUsuariosViewModel? UsuariosActiva => PantallaActiva as PantallaUsuariosViewModel;

    /// <summary>Pantalla de productos de ahorro que presenta formularios en la carcasa.</summary>
    public PantallaNormativaViewModel? ProductosAhorroActiva => PantallaActiva as PantallaNormativaViewModel;

    /// <summary>Catálogos externos cuando su formulario ocupa la ventana.</summary>
    public PantallaTiposTransaccionViewModel? TiposActiva => PantallaActiva as PantallaTiposTransaccionViewModel;

    public PantallaCatalogosExternosViewModel? CatalogosActiva => PantallaActiva as PantallaCatalogosExternosViewModel;

    /// <summary>Pantalla operativa activa que requiere confirmación modal antes de enviar.</summary>
    public IConfirmacionOperacion? ConfirmacionCreditoActiva => PantallaActiva as IConfirmacionOperacion;

    /// <summary>Pantalla activa que expone un modal o panel lateral compartido sobre la carcasa.</summary>
    public IPantallaConFormularioFlotante? FormularioFlotanteActivo => _bajaContextual ?? PantallaActiva as IPantallaConFormularioFlotante;

    /// <summary>Estado operativo visible (por ejemplo «Verificación pendiente»).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarBannerEstado))]
    public partial string? MensajeEstado { get; set; }

    /// <summary>Indica si la región de captura está habilitada para nuevas operaciones.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContenidoHabilitado), nameof(PuedeVerificarCaptura), nameof(RequiereCuentaDeCaptura), nameof(MostrarBannerEstado))]
    public partial bool CapturaHabilitada { get; set; } = true;

    /// <summary>Indica si debe mostrarse la franja operativa de estado o verificación pendiente.</summary>
    public bool MostrarBannerEstado => EstaAutenticado
        && (!string.IsNullOrWhiteSpace(MensajeEstado) || PuedeVerificarCaptura || RequiereCuentaDeCaptura);

    /// <summary>Mantiene disponibles el acceso y la verificación sin habilitar nuevas capturas.</summary>
    public bool ContenidoHabilitado => CapturaHabilitada || PantallaActiva is PantallaAdministracionViewModel or PantallaEscrituraViewModel;

    internal bool HayComandoEscrituraSinResolver => _canal?.HayComandoEscrituraSinResolver == true;

    /// <summary>Indica si la sesión actual puede consultar el resultado de la captura pendiente.</summary>
    public bool PuedeVerificarCaptura => EstaAutenticado && BuscarPantallaPendiente() is not null;

    /// <summary>Indica que hace falta iniciar sesión con la cuenta que realizó la captura.</summary>
    public bool RequiereCuentaDeCaptura => EstaAutenticado && !CapturaHabilitada && !PuedeVerificarCaptura;

    partial void OnPantallaActivaChanging(IPantalla? value)
    {
        if (!ReferenceEquals(PantallaActiva, value))
        {
            if (PantallaActiva is PantallaConConfirmacionViewModel confirmacion)
            {
                confirmacion.CancelarConfirmacion();
            }

            if (FormularioFlotanteActivo is { MostrarFormularioFlotante: true } flotante
                && flotante.CerrarFormularioFlotanteCommand.CanExecute(null))
            {
                flotante.CerrarFormularioFlotanteCommand.Execute(null);
            }
        }
    }

    partial void OnPantallaActivaChanged(IPantalla? value)
    {
        SeccionAbierta = null;
        if (_pantallaObservada is not null)
        {
            _pantallaObservada.AvisoEmitido -= AlEmitirAvisoPantalla;
            _pantallaObservada.ErrorDeVistaEmitido -= AlEmitirErrorDeVista;
            _pantallaObservada = null;
        }

        LimpiarNotificacion();

        if (value is PantallaEscrituraViewModel pantallaEscritura)
        {
            _pantallaObservada = pantallaEscritura;
            _pantallaObservada.AvisoEmitido += AlEmitirAvisoPantalla;
            _pantallaObservada.ErrorDeVistaEmitido += AlEmitirErrorDeVista;
        }
    }

    /// <summary>Desuscribe los eventos del canal para evitar fugas y actualizaciones tras el cierre.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        ReintentarConexionCommand.Cancel();
        DesbloquearSesionCommand.Cancel();
        CerrarSesionCommand.Cancel();
        CerrarSesionBloqueadaCommand.Cancel();
        CerrarSesionCommand.PropertyChanged -= AlCambiarEstadoCierreSesion;
        CerrarSesionBloqueadaCommand.PropertyChanged -= AlCambiarEstadoCierreSesion;
        DesbloquearSesionCommand.PropertyChanged -= AlCambiarEstadoCierreSesion;
        DetenerControlInactividad();
        CancelarTemporizadorNotificacion();
        CerrarBusquedaGlobal();
        DesvincularBajaContextual();

        if (_pantallaObservada is not null)
        {
            _pantallaObservada.AvisoEmitido -= AlEmitirAvisoPantalla;
            _pantallaObservada.ErrorDeVistaEmitido -= AlEmitirErrorDeVista;
            _pantallaObservada = null;
        }

        if (_pantallaLogin is not null)
        {
            _pantallaLogin.SesionIniciada -= AlIniciarSesion;
        }

        if (_canal is not null)
        {
            _canal.EstadoCambiado -= ActualizarEstadoCanal;
            _canal.ConexionPerdida -= AlPerderConexion;
            _canal.SesionExpirada -= ManejarErrorSesion;
        }

        foreach (var pantalla in _pantallasDeCaptura)
        {
            pantalla.ErrorSesion -= ManejarErrorSesion;
        }

        foreach (var apertura in _todasLasPantallas.OfType<PantallaAperturaAhorroViewModel>())
        {
            apertura.SolicitarNavegacion = null;
        }

        foreach (var pantallaDescartable in _todasLasPantallas.OfType<IDisposable>())
        {
            pantallaDescartable.Dispose();
        }
        _pantallaInicio?.Dispose();

        if (_aparienciaPropia)
        {
            _apariencia.Dispose();
        }
    }

    private void InicializarObservacionCierreSesion()
    {
        CerrarSesionCommand.PropertyChanged += AlCambiarEstadoCierreSesion;
        CerrarSesionBloqueadaCommand.PropertyChanged += AlCambiarEstadoCierreSesion;
        DesbloquearSesionCommand.PropertyChanged += AlCambiarEstadoCierreSesion;
    }

    private void AlCambiarEstadoCierreSesion(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
        {
            OnPropertyChanged(nameof(CerrandoSesion));
            OnPropertyChanged(nameof(OperacionBloqueoEnCurso));
            DesbloquearSesionCommand.NotifyCanExecuteChanged();
            CerrarSesionBloqueadaCommand.NotifyCanExecuteChanged();
        }
    }

    private void EjecutarEnHiloUi(Action accion)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _despachadorUi.Ejecutar(() =>
        {
            if (Volatile.Read(ref _liberado) == 0)
            {
                accion();
            }
        });
    }
}
