using SICAFIN.Desktop.Presentation.Lifecycle;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using SICAFIN.Desktop.Navigation.Routes;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Configuration;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellViewModel
{
    private static readonly TimeSpan AvisoInactividadPredeterminado = TimeSpan.FromMinutes(13);
    private static readonly TimeSpan BloqueoInactividadPredeterminado = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CierreTrasBloqueoPredeterminado = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IntervaloValidacionSesion = TimeSpan.FromSeconds(5);

    private IDisposable? _temporizadorInactividad;
    private long _ultimaActividad = Stopwatch.GetTimestamp();
    private long _inicioBloqueo;
    private long _ultimaValidacion = Stopwatch.GetTimestamp();
    private bool _validandoSesion;
    private TimeSpan _umbralAviso = AvisoInactividadPredeterminado;
    private TimeSpan _umbralBloqueo = BloqueoInactividadPredeterminado;
    private TimeSpan _cierreTrasBloqueo = CierreTrasBloqueoPredeterminado;

    [ObservableProperty]
    private bool _mostrarAvisoInactividad;

    [ObservableProperty]
    private bool _sesionBloqueada;

    [ObservableProperty]
    private bool _desbloqueandoSesion;

    [ObservableProperty]
    private string _claveDesbloqueo = string.Empty;

    [ObservableProperty]
    private string _errorDesbloqueo = string.Empty;

    [ObservableProperty]
    private string _tiempoParaBloqueo = string.Empty;

    public string UsuarioBloqueado => _sesion.Codigo;

    public bool PuedeDesbloquearSesion =>
        SesionBloqueada && !DesbloqueandoSesion && !string.IsNullOrWhiteSpace(ClaveDesbloqueo);

    partial void OnClaveDesbloqueoChanged(string value)
    {
        if (!string.IsNullOrEmpty(ErrorDesbloqueo)) ErrorDesbloqueo = string.Empty;
        DesbloquearSesionCommand.NotifyCanExecuteChanged();
    }

    partial void OnDesbloqueandoSesionChanged(bool value) =>
        DesbloquearSesionCommand.NotifyCanExecuteChanged();

    private void IniciarControlInactividad(IConfiguration? configuration)
    {
        _umbralAviso = LeerMinutos(configuration, "Security:Inactivity:WarningMinutes", AvisoInactividadPredeterminado);
        _umbralBloqueo = LeerMinutos(configuration, "Security:Inactivity:LockMinutes", BloqueoInactividadPredeterminado);
        _cierreTrasBloqueo = LeerMinutos(configuration, "Security:Inactivity:LogoutAfterLockMinutes", CierreTrasBloqueoPredeterminado);

        if (_umbralAviso >= _umbralBloqueo)
            _umbralAviso = TimeSpan.FromTicks(Math.Max(TimeSpan.FromSeconds(1).Ticks, _umbralBloqueo.Ticks - TimeSpan.FromMinutes(2).Ticks));

        _ultimaActividad = Stopwatch.GetTimestamp();
        _temporizadorInactividad?.Dispose();
        _temporizadorInactividad = AdaptadorUiAvalonia.IniciarTemporizador(
            TimeSpan.FromSeconds(1), AlComprobarInactividad);
    }

    private static TimeSpan LeerMinutos(IConfiguration? configuration, string clave, TimeSpan valorPredeterminado)
    {
        var texto = configuration?[clave];
        return double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutos)
               && minutos > 0
            ? TimeSpan.FromMinutes(minutos)
            : valorPredeterminado;
    }

    public void RegistrarActividadOperador()
    {
        if (_disposed || SesionBloqueada) return;
        _ultimaActividad = Stopwatch.GetTimestamp();
        MostrarAvisoInactividad = false;
        TiempoParaBloqueo = string.Empty;
    }

    [RelayCommand]
    private void MantenerSesion() => RegistrarActividadOperador();

    private void AlComprobarInactividad(object? sender, EventArgs e)
    {
        if (_disposed) return;

        if (SesionBloqueada)
        {
            if (Stopwatch.GetElapsedTime(_inicioBloqueo) >= _cierreTrasBloqueo)
                Logout();
            return;
        }

        var transcurrido = Stopwatch.GetElapsedTime(_ultimaActividad);
        if (transcurrido >= _umbralBloqueo)
        {
            BloquearSesion();
            return;
        }

        if (Stopwatch.GetElapsedTime(_ultimaValidacion) >= IntervaloValidacionSesion)
            _ = ValidarSesionEnSegundoPlanoAsync();

        if (transcurrido < _umbralAviso) return;
        MostrarAvisoInactividad = true;
        var restante = _umbralBloqueo - transcurrido;
        TiempoParaBloqueo = restante.TotalSeconds <= 60
            ? $"menos de {Math.Max(1, (int)Math.Ceiling(restante.TotalSeconds))} segundos"
            : $"{Math.Max(1, (int)Math.Ceiling(restante.TotalMinutes))} minutos";
    }

    private void BloquearSesion()
    {
        MostrarAvisoInactividad = false;
        TiempoParaBloqueo = string.Empty;
        LimpiarCredencialesBloqueo();
        SesionBloqueada = true;
        OnPropertyChanged(nameof(UsuarioBloqueado));
        DesbloquearSesionCommand.NotifyCanExecuteChanged();
    }

    partial void OnSesionBloqueadaChanged(bool value)
    {
        if (!value) return;

        _inicioBloqueo = Stopwatch.GetTimestamp();
        _sesion.Bloquear();
        AsistenteAbierto = false;
        navigationStore.Clear();
        DetenerActualizacionAvisos();
        NotificacionesAbiertas = false;
        Notificaciones.Clear();
        CantidadNoLeidas = 0;
    }

    private async Task ValidarSesionEnSegundoPlanoAsync()
    {
        if (_validacionSesion is null || _validandoSesion || !_sesion.Autenticado) return;

        _validandoSesion = true;
        _ultimaValidacion = Stopwatch.GetTimestamp();
        try { await _validacionSesion.SigueVigenteAsync(_sesion.Version, _vidaSesion.Token); }
        catch (OperationCanceledException) when (_vidaSesion.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!_disposed) navigationStore.RegistrarErrorInesperado(ex, "Verificar vigencia de sesión");
        }
        finally { _validandoSesion = false; }
    }

    private void AlRevocarSesion()
    {
        void CerrarSiRevocada()
        {
            if (!_disposed && !_sesion.Autenticado)
            {
                AsistenteAbierto = false;
                navigationStore.SolicitarCierreSesion("Su sesión dejó de estar vigente. Vuelva a ingresar.");
            }
        }

        if (!AdaptadorUiAvalonia.IntentarPostearSegundoPlano(CerrarSiRevocada)) CerrarSiRevocada();
    }

    [RelayCommand(CanExecute = nameof(PuedeDesbloquearSesion))]
    private async Task DesbloquearSesionAsync(CancellationToken ct)
    {
        if (!PuedeDesbloquearSesion || _disposed) return;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, _vidaSesion.Token);
        var sesionOriginal = new SesionDeOperacion(_sesion, ligada.Token);

        DesbloqueandoSesion = true;
        ErrorDesbloqueo = string.Empty;
        try
        {
            var resultado = await EnviarSesionAsync(
                new AutenticarUsuario(_sesion.Codigo, ClaveDesbloqueo), ligada.Token);
            LimpiarCredencialesBloqueo();
            if (!sesionOriginal.SigueAutenticada()) return;

            if (!resultado.EsExitoso)
            {
                ErrorDesbloqueo = "No se pudo desbloquear la sesión. Verifique su contraseña.";
                return;
            }

            var anterior = _sesion.Sesion;
            var nueva = resultado.Valor;
            bool cambioAcceso = anterior is null || anterior.RolId != nueva.RolId
                || !anterior.Permisos.ToHashSet(StringComparer.OrdinalIgnoreCase)
                    .SetEquals(nueva.Permisos)
                || anterior.Nombres != nueva.Nombres || anterior.Rol != nueva.Rol;
            _sesion.Iniciar(nueva);
            if (cambioAcceso)
            {
                SidebarViewModel.ActualizarSesion(nueva.Nombres, nueva.Rol,
                    PuedeNavegarA);
                navigationStore.CloseModal();
                VersionMenu++;
                _navigator.ActualizarIdentidad(nueva.Nombres, nueva.Rol);
            }
            SesionBloqueada = false;
            _ultimaActividad = Stopwatch.GetTimestamp();
            NavegarA(Rutas.Inicio);
            IniciarActualizacionAvisos();
            _ = CargarNotificacionesAsync(_vidaSesion.Token);
            OnPropertyChanged(nameof(UsuarioBloqueado));
        }
        catch (OperationCanceledException)
        {
            LimpiarCredencialesBloqueo();
        }
        catch (Exception ex)
        {
            LimpiarCredencialesBloqueo();
            if (!sesionOriginal.SigueAutenticada()) return;
            var referencia = navigationStore.RegistrarErrorInesperado(ex, "Desbloqueo de sesión");
            ErrorDesbloqueo = $"No se pudo desbloquear la sesión. Informe la referencia {referencia}.";
        }
        finally
        {
            DesbloqueandoSesion = false;
        }
    }

    private void LimpiarCredencialesBloqueo() => ClaveDesbloqueo = string.Empty;

    private void DetenerControlInactividad()
    {
        _temporizadorInactividad?.Dispose();
        _temporizadorInactividad = null;
        LimpiarCredencialesBloqueo();
    }
}
