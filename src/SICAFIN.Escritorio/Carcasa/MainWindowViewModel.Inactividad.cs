using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.ControlAcceso;

namespace SICAFIN.Escritorio;

public sealed partial class MainWindowViewModel
{
    internal TimeSpan AvisoInactividad { get; set; } = TimeSpan.FromMinutes(13);
    internal TimeSpan LimiteInactividad { get; set; } = TimeSpan.FromMinutes(15);
    internal TimeSpan LimiteBloqueo { get; set; } = TimeSpan.FromMinutes(15);

    private readonly Lock _bloqueoInactividad = new();
    private ITimer? _temporizadorInactividad;
    private long _ultimaActividad;
    private long _inicioBloqueo;
    private long _generacionInactividad;

    internal Action? SolicitarCerrarVentanasSuperpuestas { get; set; }

    [ObservableProperty]
    public partial bool SesionBloqueada { get; private set; }

    [ObservableProperty]
    public partial bool MostrarAvisoInactividad { get; private set; }

    [ObservableProperty]
    public partial string TiempoParaBloqueo { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ClaveDesbloqueo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorDesbloqueo { get; private set; } = string.Empty;

    /// <summary>Indica si hay un cierre de sesión en curso desde la carcasa o la capa de bloqueo.</summary>
    public bool CerrandoSesion => CerrarSesionCommand.IsRunning || CerrarSesionBloqueadaCommand.IsRunning;

    [ObservableProperty]
    public partial string AdvertenciaBloqueo { get; private set; } = string.Empty;

    internal void IniciarControlInactividad()
    {
        DetenerControlInactividad();
        if (!EstaAutenticado || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _canal?.EstablecerBloqueoSesion(false);
        lock (_bloqueoInactividad)
        {
            _ultimaActividad = _reloj.GetTimestamp();
            var generacion = _generacionInactividad;
            _temporizadorInactividad = _reloj.CreateTimer(
                _ => EjecutarEnHiloUi(() => EvaluarInactividad(generacion)),
                null, AvisoInactividad, Timeout.InfiniteTimeSpan);
        }
    }

    internal void RegistrarActividad()
    {
        ITimer? temporizador;
        long ultima;
        long generacion;
        lock (_bloqueoInactividad)
        {
            if (!EstaAutenticado || SesionBloqueada || _temporizadorInactividad is null)
            {
                return;
            }

            temporizador = _temporizadorInactividad;
            ultima = _ultimaActividad;
            generacion = _generacionInactividad;
        }

        // No aceptar actividad tardía si el callback del reloj aún espera al hilo de UI.
        if (_reloj.GetElapsedTime(ultima) >= LimiteInactividad)
        {
            EvaluarInactividad(generacion);
            return;
        }

        lock (_bloqueoInactividad)
        {
            if (!ReferenceEquals(_temporizadorInactividad, temporizador) || generacion != _generacionInactividad || SesionBloqueada)
            {
                return;
            }

            _ultimaActividad = _reloj.GetTimestamp();
            temporizador.Change(AvisoInactividad, Timeout.InfiniteTimeSpan);
        }

        MostrarAvisoInactividad = false;
        TiempoParaBloqueo = string.Empty;
    }

    [RelayCommand]
    private void ContinuarTrabajando() => RegistrarActividad();

    private void EvaluarInactividad(long generacion)
    {
        ITimer? temporizador;
        long ultima;
        long inicioBloqueo;
        lock (_bloqueoInactividad)
        {
            if (generacion != _generacionInactividad || !EstaAutenticado || _temporizadorInactividad is null)
            {
                return;
            }

            temporizador = _temporizadorInactividad;
            ultima = _ultimaActividad;
            inicioBloqueo = _inicioBloqueo;
        }

        if (SesionBloqueada)
        {
            var transcurridoBloqueo = _reloj.GetElapsedTime(inicioBloqueo);
            if (transcurridoBloqueo < LimiteBloqueo)
            {
                CambiarTemporizadorInactividad(temporizador, generacion, LimiteBloqueo - transcurridoBloqueo);
                return;
            }

            if (DesbloquearSesionCommand.IsRunning)
            {
                CambiarTemporizadorInactividad(temporizador, generacion, TimeSpan.FromSeconds(1));
                return;
            }

            if (HayComandoEscrituraSinResolver)
            {
                AdvertenciaBloqueo = "Hay una operación de escritura sin resolver. Desbloquee la sesión para verificar su resultado.";
                CambiarTemporizadorInactividad(temporizador, generacion, TimeSpan.FromSeconds(5));
            }
            else
            {
                CambiarTemporizadorInactividad(temporizador, generacion, Timeout.InfiniteTimeSpan);
                _ = CerrarSesionBloqueadaConRegistroAsync();
            }
            return;
        }

        var transcurrido = _reloj.GetElapsedTime(ultima);
        if (transcurrido >= LimiteInactividad)
        {
            lock (_bloqueoInactividad)
            {
                if (generacion != _generacionInactividad || !ReferenceEquals(_temporizadorInactividad, temporizador))
                {
                    return;
                }

                _inicioBloqueo = _reloj.GetTimestamp();
                temporizador.Change(LimiteBloqueo, Timeout.InfiniteTimeSpan);
            }

            MostrarAvisoInactividad = false;
            TiempoParaBloqueo = string.Empty;
            ReintentarConexionCommand.Cancel();
            CerrarBusquedaGlobal();
            CerrarAyuda();
            CerrarApariencia();
            LimpiarNotificacion();
            SolicitarCerrarVentanasSuperpuestas?.Invoke();
            SesionBloqueada = true;
            _canal?.EstablecerBloqueoSesion(true);
            _ = BloquearSesionEnServidorAsync(generacion);
        }
        else if (transcurrido >= AvisoInactividad)
        {
            var restante = LimiteInactividad - transcurrido;
            var segundos = (int)Math.Ceiling(restante.TotalSeconds);
            TiempoParaBloqueo = $"{segundos / 60:00}:{segundos % 60:00}";
            MostrarAvisoInactividad = true;
            CambiarTemporizadorInactividad(temporizador, generacion, TimeSpan.FromSeconds(1));
        }
        else
        {
            CambiarTemporizadorInactividad(temporizador, generacion, AvisoInactividad - transcurrido);
        }
    }

    private void CambiarTemporizadorInactividad(ITimer temporizador, long generacion, TimeSpan vencimiento)
    {
        lock (_bloqueoInactividad)
        {
            if (generacion == _generacionInactividad && ReferenceEquals(_temporizadorInactividad, temporizador))
            {
                temporizador.Change(vencimiento, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private async Task BloquearSesionEnServidorAsync(long generacion)
    {
        if (_canal is null || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        try
        {
            var cliente = _canal.ClienteParaDesbloqueo<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
            using var llamada = cliente.BloquearSesionAsync(
                new BloquearSesionSolicitud(),
                deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(5)));
            await llamada.ResponseAsync;
        }
        catch (Exception ex) when (ex is RpcException or OperationCanceledException or ObjectDisposedException)
        {
            if (generacion == Volatile.Read(ref _generacionInactividad) && Volatile.Read(ref _liberado) == 0)
            {
                Trace.TraceWarning("No se pudo marcar el bloqueo de sesión en el servidor: {0}", ex.GetType().Name);
            }
        }
    }

    private async Task CerrarSesionBloqueadaConRegistroAsync()
    {
        try
        {
            await CerrarSesionBloqueadaCommand.ExecuteAsync(null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning("No se pudo completar el cierre automático por inactividad: {0}", ex.GetType().Name);
        }
    }

    private void DetenerControlInactividad()
    {
        ITimer? anterior;
        lock (_bloqueoInactividad)
        {
            _generacionInactividad++;
            anterior = _temporizadorInactividad;
            _temporizadorInactividad = null;
        }

        anterior?.Dispose();
        _canal?.EstablecerBloqueoSesion(false);
        SesionBloqueada = false;
        MostrarAvisoInactividad = false;
        TiempoParaBloqueo = string.Empty;
        ClaveDesbloqueo = string.Empty;
        ErrorDesbloqueo = string.Empty;
        AdvertenciaBloqueo = string.Empty;
    }

    [RelayCommand]
    private async Task DesbloquearSesionAsync(CancellationToken ct)
    {
        if (!EstaAutenticado || !SesionBloqueada || CerrandoSesion || string.IsNullOrEmpty(ClaveDesbloqueo))
        {
            return;
        }

        var generacion = Volatile.Read(ref _generacionInactividad);
        var clave = ClaveDesbloqueo;
        ClaveDesbloqueo = string.Empty;
        ErrorDesbloqueo = string.Empty;
        try
        {
            if (_canal is null)
            {
                ErrorDesbloqueo = "No se pudo conectar con el servicio.";
                return;
            }

            var cliente = _canal.ClienteParaDesbloqueo<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>();
            using var llamada = cliente.DesbloquearSesionAsync(new DesbloquearSesionSolicitud { Clave = clave },
                deadline: _canal.CalcularPlazoUtc(TimeSpan.FromSeconds(10)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;

            if (generacion != Volatile.Read(ref _generacionInactividad) || !EstaAutenticado || !SesionBloqueada || Volatile.Read(ref _liberado) != 0)
            {
                return;
            }

            if (respuesta.Exito)
            {
                _canal.ActualizarTokenSesion(respuesta.NuevoToken);
                IniciarControlInactividad();
            }
            else if (respuesta.Error?.Codigo is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
            {
                ManejarErrorSesion(respuesta.Error.Codigo);
            }
            else
            {
                ErrorDesbloqueo = "No se pudo desbloquear la sesión. Verifique su contraseña.";
            }
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unauthenticated
            || ex.Trailers.GetValue("codigo-error") is "E-SEG-SESION" or "E-SEG-SESION-VENCIDA")
        {
            if (generacion == Volatile.Read(ref _generacionInactividad) && Volatile.Read(ref _liberado) == 0)
            {
                var codigo = ex.Trailers.GetValue("codigo-error");
                ManejarErrorSesion(codigo is "E-SEG-SESION-VENCIDA" ? codigo : "E-SEG-SESION");
            }
        }
        catch (Exception ex) when (ex is RpcException or OperationCanceledException or ObjectDisposedException)
        {
            if (generacion == Volatile.Read(ref _generacionInactividad) && Volatile.Read(ref _liberado) == 0)
            {
                ErrorDesbloqueo = "No se pudo desbloquear la sesión. Intente nuevamente.";
            }
        }
    }

    [RelayCommand]
    private async Task CerrarSesionBloqueadaAsync(CancellationToken ct)
    {
        ClaveDesbloqueo = string.Empty;
        if (!EstaAutenticado || !SesionBloqueada || CerrarSesionCommand.IsRunning || DesbloquearSesionCommand.IsRunning)
        {
            return;
        }

        if (HayComandoEscrituraSinResolver)
        {
            AdvertenciaBloqueo = "Hay una operación de escritura sin resolver. Desbloquee la sesión para verificar su resultado.";
            return;
        }

        await CerrarSesionAsync(permitirEnBloqueo: true, ct);
    }
}
