using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia.Platform;
using Avalonia.Styling;
using Microsoft.Win32.SafeHandles;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Puerto para detectar y observar cambios de tema en el sistema operativo.</summary>
internal interface IDetectorTemaSistema
{
    bool? LeerAppsUsaTemaClaro();

    IDisposable? ObservarCambios(Action alCambiar);
}

/// <summary>Puerto de persistencia local para la preferencia de apariencia del equipo.</summary>
internal interface IAlmacenPreferenciaApariencia
{
    ModoApariencia Cargar();

    void Guardar(ModoApariencia modo);
}

/// <summary>Preferencia local de apariencia del equipo; no modifica la sesión ni los datos financieros.</summary>
public sealed class ServicioApariencia : IServicioApariencia
{
    private readonly IAlmacenPreferenciaApariencia? _almacen;
    private readonly IDetectorTemaSistema _detectorTemaSistema;
    private int _liberado;
    private IDisposable? _vigilanteSistema;
    private IPlatformSettings? _platformSettings;
    private SynchronizationContext? _contextoUi;

    /// <summary>Inicializa el servicio leyendo la preferencia guardada en el perfil local del usuario.</summary>
    public ServicioApariencia()
        : this(ObtenerRutaPorDefecto(), null)
    {
    }

    internal ServicioApariencia(string? rutaArchivo, Func<bool?>? lectorTemaWindows = null)
        : this(
            string.IsNullOrWhiteSpace(rutaArchivo) ? null : new AlmacenArchivoApariencia(rutaArchivo),
            lectorTemaWindows is null
                ? new DetectorTemaWindows()
                : new DetectorTemaDelegado(lectorTemaWindows))
    {
    }

    internal ServicioApariencia(
        IAlmacenPreferenciaApariencia? almacen,
        IDetectorTemaSistema detectorTemaSistema)
    {
        ArgumentNullException.ThrowIfNull(detectorTemaSistema);

        _almacen = almacen;
        _detectorTemaSistema = detectorTemaSistema;
        Modo = _almacen?.Cargar() ?? ModoApariencia.Claro;
    }

    /// <inheritdoc />
    public ModoApariencia Modo { get; private set; } = ModoApariencia.Claro;

    /// <inheritdoc />
    public void Aplicar()
    {
        if (Volatile.Read(ref _liberado) != 0 || !AdaptadorUiAvalonia.EstaEnHiloUi)
        {
            return;
        }

        if (_platformSettings is null && AdaptadorUiAvalonia.ObtenerPlatformSettings(out var contextoUi) is { } settings)
        {
            _contextoUi = contextoUi;
            _platformSettings = settings;
            settings.ColorValuesChanged += AlCambiarColoresSistema;
        }
        else if (_contextoUi is null)
        {
            _contextoUi = AdaptadorUiAvalonia.CapturarContextoUiSiActivo();
        }

        var tema = Modo switch
        {
            ModoApariencia.Oscuro => ThemeVariant.Dark,
            ModoApariencia.Sistema => ObtenerTemaSistema(),
            _ => ThemeVariant.Light,
        };

        if (!AdaptadorUiAvalonia.IntentarAplicarTema(tema))
        {
            return;
        }

        if (Modo == ModoApariencia.Sistema)
        {
            _vigilanteSistema ??= _detectorTemaSistema.ObservarCambios(NotificarCambioSistemaEnUi);
        }
        else
        {
            _vigilanteSistema?.Dispose();
            _vigilanteSistema = null;
        }
    }

    /// <inheritdoc />
    public string? EstablecerModo(ModoApariencia modo)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _liberado) != 0, this);
        if (!Enum.IsDefined(modo))
        {
            throw new ArgumentOutOfRangeException(nameof(modo));
        }

        Modo = modo;
        Aplicar();
        if (_almacen is null)
        {
            return null;
        }

        try
        {
            _almacen.Guardar(modo);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            Trace.TraceWarning("No se pudo guardar la preferencia de apariencia: {0}", ex.Message);
            return "El tema se aplicó, pero no pudo guardarse para el próximo inicio.";
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        _vigilanteSistema?.Dispose();
        _vigilanteSistema = null;
        if (_platformSettings is not null)
        {
            _platformSettings.ColorValuesChanged -= AlCambiarColoresSistema;
            _platformSettings = null;
        }
    }

    internal static ThemeVariant ResolverTemaSistema(bool? appsUsaTemaClaro, PlatformThemeVariant? temaPlataforma) =>
        appsUsaTemaClaro.HasValue
            ? (appsUsaTemaClaro.Value ? ThemeVariant.Light : ThemeVariant.Dark)
            : temaPlataforma == PlatformThemeVariant.Dark ? ThemeVariant.Dark : ThemeVariant.Light;

    private static string ObtenerRutaPorDefecto() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SICAFIN",
            "apariencia.json");

    private void NotificarCambioSistemaEnUi() =>
        AdaptadorUiAvalonia.EjecutarEnContextoOActual(_contextoUi, ActualizarTemaSistema);

    private void AlCambiarColoresSistema(object? sender, PlatformColorValues e) =>
        NotificarCambioSistemaEnUi();

    private void ActualizarTemaSistema()
    {
        if (Volatile.Read(ref _liberado) != 0 || Modo != ModoApariencia.Sistema)
        {
            return;
        }

        var tema = ObtenerTemaSistema();
        AdaptadorUiAvalonia.IntentarActualizarTemaSiDistinto(tema);
    }

    private ThemeVariant ObtenerTemaSistema()
    {
        bool? appsUsaTemaClaro = null;
        try
        {
            appsUsaTemaClaro = _detectorTemaSistema.LeerAppsUsaTemaClaro();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Trace.TraceWarning("No se pudo consultar el tema del sistema Windows: {0}", ex.Message);
        }

        return ResolverTemaSistema(appsUsaTemaClaro, _platformSettings?.GetColorValues().ThemeVariant);
    }

    private sealed record PreferenciaApariencia(string? Modo, string? Mode = null);

    private sealed class AlmacenArchivoApariencia(string rutaArchivo) : IAlmacenPreferenciaApariencia
    {
        public ModoApariencia Cargar()
        {
            try
            {
                var preferencia = ArchivoPreferencias.Leer<PreferenciaApariencia>(rutaArchivo);
                return ParsearModo(preferencia?.Modo ?? preferencia?.Mode);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
            {
                Trace.TraceWarning("No se pudo leer la preferencia de apariencia; se usará modo claro: {0}", ex.Message);
                return ModoApariencia.Claro;
            }
        }

        public void Guardar(ModoApariencia modo) =>
            ArchivoPreferencias.Guardar(rutaArchivo, new PreferenciaApariencia(modo.ToString()));

        private static ModoApariencia ParsearModo(string? valor) =>
            valor?.Trim().ToUpperInvariant() switch
            {
                "OSCURO" or "DARK" => ModoApariencia.Oscuro,
                "SISTEMA" or "SYSTEM" => ModoApariencia.Sistema,
                _ => ModoApariencia.Claro,
            };
    }

    private sealed class DetectorTemaDelegado(Func<bool?> lector) : IDetectorTemaSistema
    {
        public bool? LeerAppsUsaTemaClaro() => lector();

        public IDisposable? ObservarCambios(Action alCambiar) => null;
    }

    private sealed class DetectorTemaWindows : IDetectorTemaSistema
    {
        private const string SubclavePersonalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const uint RrfRtRegDword = 0x00000010;
        private const uint KeyNotify = 0x0010;
        private const uint RegNotifyChangeLastSet = 0x00000004;
        private static readonly nint HkeyCurrentUser = unchecked((nint)(int)0x80000001);

        public bool? LeerAppsUsaTemaClaro()
        {
            if (!OperatingSystem.IsWindows())
            {
                return null;
            }

            uint tamano = sizeof(uint);
            var codigo = RegGetValueW(
                HkeyCurrentUser,
                SubclavePersonalize,
                "AppsUseLightTheme",
                RrfRtRegDword,
                out _,
                out var valor,
                ref tamano);
            return codigo == 0 ? valor != 0 : null;
        }

        public IDisposable? ObservarCambios(Action alCambiar)
        {
            if (!OperatingSystem.IsWindows())
            {
                return null;
            }

            var codigo = RegOpenKeyExW(HkeyCurrentUser, SubclavePersonalize, 0, KeyNotify, out var hkey);
            if (codigo != 0 || hkey.IsInvalid)
            {
                hkey.Dispose();
                return null;
            }

            return new VigilanteRegistroWindows(hkey, alCambiar);
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int RegGetValueW(
            nint hkey,
            string? lpSubKey,
            string? lpValue,
            uint dwFlags,
            out uint pdwType,
            out uint pvData,
            ref uint pcbData);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int RegOpenKeyExW(
            nint hkey,
            string lpSubKey,
            uint ulOptions,
            uint samDesired,
            out SafeRegistryHandle phkResult);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int RegNotifyChangeKeyValue(
            SafeRegistryHandle hkey,
            [MarshalAs(UnmanagedType.Bool)] bool bWatchSubtree,
            uint dwNotifyFilter,
            nint hEvent,
            [MarshalAs(UnmanagedType.Bool)] bool fAsynchronous);

        private sealed class VigilanteRegistroWindows : IDisposable
        {
            private readonly SafeRegistryHandle _hkey;
            private readonly Action _alCambiar;
            private readonly CancellationTokenSource _cts = new();
            private readonly AutoResetEvent _eventoCambio = new(false);
            private readonly Thread _hilo;
            private int _liberado;

            public VigilanteRegistroWindows(SafeRegistryHandle hkey, Action alCambiar)
            {
                _hkey = hkey;
                _alCambiar = alCambiar;
                _hilo = new Thread(BucleObservacion)
                {
                    IsBackground = true,
                    Name = "SICAFIN.ObservadorTemaWindows",
                };
                _hilo.Start();
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _liberado, 1) != 0)
                {
                    return;
                }

                _cts.Cancel();
                var termino = _hilo.Join(TimeSpan.FromSeconds(2));
                if (termino)
                {
                    _hkey.Dispose();
                    _eventoCambio.Dispose();
                    _cts.Dispose();
                }
            }

            private void BucleObservacion()
            {
                try
                {
                    WaitHandle[] manejadores = [_eventoCambio, _cts.Token.WaitHandle];
                    var safeEvento = _eventoCambio.SafeWaitHandle;

                    while (!_cts.IsCancellationRequested)
                    {
                        var refAdquirida = false;
                        int codigo;
                        try
                        {
                            safeEvento.DangerousAddRef(ref refAdquirida);
                            codigo = RegNotifyChangeKeyValue(_hkey, false, RegNotifyChangeLastSet, safeEvento.DangerousGetHandle(), true);
                        }
                        finally
                        {
                            if (refAdquirida)
                            {
                                safeEvento.DangerousRelease();
                            }
                        }

                        if (codigo != 0)
                        {
                            break;
                        }

                        var senal = WaitHandle.WaitAny(manejadores);
                        if (senal != 0 || _cts.IsCancellationRequested)
                        {
                            break;
                        }

                        _alCambiar();
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Liberación concurrente durante cierre de la aplicación.
                }
                finally
                {
                    if (Volatile.Read(ref _liberado) != 0)
                    {
                        _hkey.Dispose();
                        _eventoCambio.Dispose();
                        _cts.Dispose();
                    }
                }
            }
        }
    }
}
