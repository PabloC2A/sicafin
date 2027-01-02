using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    /// <summary>Indica si el usuario ya completó el inicio de sesión vigente.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarSesionSinModulos), nameof(InicialUsuario), nameof(EtiquetaUsuario), nameof(SubtituloUsuario))]
    [NotifyPropertyChangedFor(nameof(PantallasBarraLateral), nameof(TienePantallasBarraLateral))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(TieneAccesosRapidosBarraLateral), nameof(ElementosMenuLateral), nameof(TieneElementosMenuLateral))]
    [NotifyPropertyChangedFor(nameof(PuedeVerificarCaptura), nameof(RequiereCuentaDeCaptura), nameof(MostrarBannerEstado))]
    [NotifyCanExecuteChangedFor(nameof(DesbloquearSesionCommand), nameof(CerrarSesionBloqueadaCommand))]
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
    /// <c>E-SEG-SESION-VENCIDA</c>.
    ///</summary>
    public void ManejarErrorSesion(string? codigoError)
    {
        if (Volatile.Read(ref _liberado) != 0 || !EstaAutenticado)
        {
            return;
        }

        if (!string.Equals(codigoError, "E-SEG-SESION", StringComparison.Ordinal)
            && !string.Equals(codigoError, "E-SEG-SESION-VENCIDA", StringComparison.Ordinal)
            && !string.Equals(codigoError, "E-SEG-USUARIO-INACTIVO", StringComparison.Ordinal))
        {
            return;
        }

        var mensaje = string.Equals(codigoError, "E-SEG-USUARIO-INACTIVO", StringComparison.Ordinal)
            ? "Su cuenta dejó de estar activa; contacte al administrador."
            : "Su sesión expiró o dejó de ser válida; inicie sesión nuevamente.";

        VolverAlAcceso(null, (TipoNotificacion.Error, "Sesión finalizada", mensaje));
    }

    [RelayCommand]
    private void ReautenticarCaptura()
    {
        if (RequiereCuentaDeCaptura && !SesionBloqueada)
        {
            VolverAlAcceso(null, (TipoNotificacion.Error, "Verificación pendiente", "Inicie sesión con la cuenta que inició la operación pendiente."));
        }
    }

    [RelayCommand]
    private async Task VerificarCapturaAsync()
    {
        if (EstaAutenticado && !SesionBloqueada && BuscarPantallaPendiente() is { Ocupado: false } pantalla)
        {
            await pantalla.VerificarCommand.ExecuteAsync(null);
            if (EstaAutenticado && !SesionBloqueada)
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

    /// <summary>Cierra la sesión vigente en el servidor y regresa a la pantalla de acceso.</summary>
    [RelayCommand]
    private Task CerrarSesionAsync(CancellationToken ct = default) =>
        CerrarSesionAsync(permitirEnBloqueo: false, ct);

    private async Task CerrarSesionAsync(bool permitirEnBloqueo, CancellationToken ct = default)
    {
        if (!EstaAutenticado || (SesionBloqueada && !permitirEnBloqueo))
        {
            return;
        }

        DesbloquearSesionCommand.Cancel();

        if (MostrarDialogoConexion)
        {
            if (HayComandoEscrituraSinResolver)
            {
                MensajeConexion = "Hay una operación de escritura sin resolver. Verifique su resultado antes de cerrar sesión.";
                return;
            }

            _revisionConexion++;
            ReintentarConexionCommand.Cancel();
        }

        var generacion = Volatile.Read(ref _generacionInactividad);

        if (_canal is not null)
        {
            try
            {
                var cliente = SesionBloqueada
                    ? _canal.ClienteParaDesbloqueo<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    : _canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
                using var llamada = cliente.CerrarSesionAsync(
                    new CerrarSesionSolicitud(),
                    deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)),
                    cancellationToken: ct);
                await llamada.ResponseAsync;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is RpcException or OperationCanceledException or ObjectDisposedException)
            {
                Trace.TraceWarning("No se pudo confirmar el cierre de sesión en el servidor; se cierra localmente: {0}", ex.GetType().Name);
            }
        }

        if (generacion == Volatile.Read(ref _generacionInactividad) && Volatile.Read(ref _liberado) == 0)
        {
            VolverAlAcceso(
                null,
                (TipoNotificacion.Exito, "Sesión cerrada", "Sesión cerrada correctamente."));
        }
    }

    private void VolverAlAcceso(
        string? mensaje,
        (TipoNotificacion Tipo, string Titulo, string Mensaje)? notificacion = null)
    {
        if (Volatile.Read(ref _liberado) != 0 || !EstaAutenticado)
        {
            return;
        }

        _canal?.EstablecerSesion(null);
        EjecutarEnHiloUi(() =>
        {
            if (Volatile.Read(ref _liberado) != 0 || !EstaAutenticado)
            {
                return;
            }

            ReintentarConexionCommand.Cancel();
            DesbloquearSesionCommand.Cancel();
            CerrarSesionCommand.Cancel();
            CerrarSesionBloqueadaCommand.Cancel();
            SolicitarCerrarVentanasSuperpuestas?.Invoke();
            foreach (var pantalla in _pantallasDeCaptura)
            {
                pantalla.CambiarUsuario(null);
            }

            SeccionAbierta = null;
            MostrarModalApariencia = false;
            EstaAutenticado = false;
            MostrarDialogoConexion = false;
            _revisionConexion++;
            UsuarioAutenticado = null;
            LimpiarNotificacion();
            Pantallas = _pantallaLogin is not null ? [_pantallaLogin] : [];
            PantallaActiva = _pantallaLogin;
            MensajeEstado = mensaje;
            if (notificacion is { } aviso)
            {
                MostrarNotificacion(aviso.Tipo, aviso.Mensaje, aviso.Titulo);
            }
        });
    }

    private void AlIniciarSesion(ResultadoInicioSesionCliente sesion)
    {
        if (Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _canal?.EstablecerSesion(sesion.TokenSesion);
        var contexto = new ContextoSesionCliente(sesion);
        var pantallasAutorizadas = _todasLasPantallas
            .Where(p => RegistroDescriptoresPantallas.PuedeAcceder(p, contexto))
            .ToArray();

        EjecutarEnHiloUi(() =>
        {
            _contextoBusquedaGlobal = contexto;
            EstaAutenticado = true;
            UsuarioAutenticado = contexto.NombreUsuario;
            MensajeEstado = _canal?.ObtenerEstadoActual().MensajeEstado;
            Pantallas = pantallasAutorizadas;
            PantallaActiva = pantallasAutorizadas.FirstOrDefault(p => p is not PantallaBajaSocioViewModel);
            foreach (var pantalla in _pantallasDeCaptura)
            {
                pantalla.CambiarUsuario(contexto.UsuarioId);
                pantalla.AplicarSesion(contexto);
            }

            IniciarControlInactividad();
            if (pantallasAutorizadas.Length > 0)
            {
                AbrirSeccion("Inicio");
            }
        });
    }

    private void ActualizarEstadoCanal()
    {
        if (_canal is null || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        EjecutarEnHiloUi(() =>
        {
            if (_canal is not null)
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
