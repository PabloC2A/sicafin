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

    private ITimer? _temporizadorInactividad;
    private long _ultimaActividad;
    private long _inicioBloqueo;
    private long _generacionInactividad;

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

    [ObservableProperty]
    public partial string AdvertenciaBloqueo { get; private set; } = string.Empty;

    internal void IniciarControlInactividad()
    {
        DetenerControlInactividad();
        if (!EstaAutenticado || Volatile.Read(ref _liberado) != 0)
        {
            return;
        }

        _ultimaActividad = _reloj.GetTimestamp();
        var generacion = _generacionInactividad;
        _temporizadorInactividad = _reloj.CreateTimer(
            _ => EjecutarEnHiloUi(() => EvaluarInactividad(generacion)),
            null, AvisoInactividad, Timeout.InfiniteTimeSpan);
    }

    internal void RegistrarActividad()
    {
        if (!EstaAutenticado || SesionBloqueada || _temporizadorInactividad is null)
        {
            return;
        }

        // No aceptar actividad tardía si el callback del reloj aún espera al hilo de UI.
        if (_reloj.GetElapsedTime(_ultimaActividad) >= LimiteInactividad)
        {
            EvaluarInactividad(_generacionInactividad);
            return;
        }

        _ultimaActividad = _reloj.GetTimestamp();
        MostrarAvisoInactividad = false;
        TiempoParaBloqueo = string.Empty;
        _temporizadorInactividad.Change(AvisoInactividad, Timeout.InfiniteTimeSpan);
    }

    [RelayCommand]
    private void ContinuarTrabajando() => RegistrarActividad();

    private void EvaluarInactividad(long generacion)
    {
        if (generacion != _generacionInactividad || !EstaAutenticado || _temporizadorInactividad is null)
        {
            return;
        }

        if (SesionBloqueada)
        {
            if (_reloj.GetElapsedTime(_inicioBloqueo) < LimiteBloqueo)
            {
                return;
            }

            if (DesbloquearSesionCommand.IsRunning)
            {
                _temporizadorInactividad.Change(TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
                return;
            }

            _temporizadorInactividad.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            if (HayComandoEscrituraSinResolver)
            {
                AdvertenciaBloqueo = "Hay una operación de escritura sin resolver. Desbloquee la sesión para verificar su resultado.";
            }
            else
            {
                _ = CerrarSesionBloqueadaAsync();
            }
            return;
        }

        var transcurrido = _reloj.GetElapsedTime(_ultimaActividad);
        if (transcurrido >= LimiteInactividad)
        {
            _inicioBloqueo = _reloj.GetTimestamp();
            MostrarAvisoInactividad = false;
            TiempoParaBloqueo = string.Empty;
            CerrarBusquedaGlobal();
            CerrarAyuda();
            LimpiarNotificacion();
            SesionBloqueada = true;
            _temporizadorInactividad.Change(LimiteBloqueo, Timeout.InfiniteTimeSpan);
        }
        else if (transcurrido >= AvisoInactividad)
        {
            var restante = LimiteInactividad - transcurrido;
            var segundos = (int)Math.Ceiling(restante.TotalSeconds);
            TiempoParaBloqueo = $"{segundos / 60:00}:{segundos % 60:00}";
            MostrarAvisoInactividad = true;
            _temporizadorInactividad.Change(TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
        }
        else
        {
            _temporizadorInactividad.Change(AvisoInactividad - transcurrido, Timeout.InfiniteTimeSpan);
        }
    }

    private void DetenerControlInactividad()
    {
        _generacionInactividad++;
        _temporizadorInactividad?.Dispose();
        _temporizadorInactividad = null;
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
        if (!EstaAutenticado || !SesionBloqueada || CerrarSesionCommand.IsRunning || string.IsNullOrEmpty(ClaveDesbloqueo))
        {
            return;
        }

        var generacion = _generacionInactividad;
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

            if (generacion != _generacionInactividad || !EstaAutenticado || !SesionBloqueada || Volatile.Read(ref _liberado) != 0)
            {
                return;
            }

            if (respuesta.Exito)
            {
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
            if (generacion == _generacionInactividad && Volatile.Read(ref _liberado) == 0)
            {
                var codigo = ex.Trailers.GetValue("codigo-error");
                ManejarErrorSesion(codigo is "E-SEG-SESION-VENCIDA" ? codigo : "E-SEG-SESION");
            }
        }
        catch (Exception ex) when (ex is RpcException or OperationCanceledException or ObjectDisposedException)
        {
            if (generacion == _generacionInactividad && Volatile.Read(ref _liberado) == 0)
            {
                ErrorDesbloqueo = "No se pudo desbloquear la sesión. Intente nuevamente.";
            }
        }
    }

    [RelayCommand]
    private async Task CerrarSesionBloqueadaAsync()
    {
        if (!EstaAutenticado || !SesionBloqueada || DesbloquearSesionCommand.IsRunning)
        {
            return;
        }

        if (HayComandoEscrituraSinResolver)
        {
            AdvertenciaBloqueo = "Hay una operación de escritura sin resolver. Desbloquee la sesión para verificar su resultado.";
            return;
        }

        await CerrarSesionCommand.ExecuteAsync(null);
    }
}
