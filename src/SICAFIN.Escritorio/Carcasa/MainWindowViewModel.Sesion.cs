using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    /// <summary>Indica si el usuario ya completó el inicio de sesión vigente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos), nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    [NotifyPropertyChangedFor(nameof(PantallasBarraLateral), nameof(TienePantallasBarraLateral))]
    [NotifyPropertyChangedFor(nameof(PuedeVerificarCaptura), nameof(RequiereCuentaDeCaptura), nameof(MostrarBannerEstado))]
    public partial bool EstaAutenticado { get; set; }

    /// <summary>Indica si la sesión se abrió y todavía no hay pantallas disponibles para sus permisos.</summary>
    public bool MostrarSesionSinModulos => EstaAutenticado && Pantallas.Count == 0;

    /// <summary>Nombre del usuario autenticado actualmente, o <c>null</c> sin sesión.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    public partial string? UsuarioAutenticado { get; set; }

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
            LimpiarNotificacion();
            Pantallas = _pantallaLogin is not null ? [_pantallaLogin] : [];
            PantallaActiva = _pantallaLogin;
            MensajeEstado = mensaje;
        });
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
                PantallaCajasViewModel or PantallaTiposTransaccionViewModel =>
                    esAdministrador && !esAuditor && p.Permisos.Any(permisosUsuario.Contains),
                PantallaRegistroOrganoViewModel or PantallaRegistroSesionViewModel or PantallaAdoptarResolucionViewModel =>
                    !esAuditor && sesion.Roles.Contains("SECRETARIO", StringComparer.Ordinal)
                    && p.Permisos.Any(permisosUsuario.Contains),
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
                else if (pantalla is PantallaUsuariosViewModel usuarios)
                {
                    usuarios.EstablecerAutorizacionAcceso(esAdministrador && !esAuditor
                        && permisosUsuario.Contains(PantallaUsuariosViewModel.PermisoGestionarAcceso));
                }
            }

            EstaAutenticado = true;
            UsuarioAutenticado = sesion.NombreUsuario;
            MensajeEstado = _canal?.ObtenerEstadoActual().MensajeEstado;
            Pantallas = pantallasAutorizadas;
            PantallaActiva = pantallasAutorizadas.FirstOrDefault();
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
