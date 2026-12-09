using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia.Platform;
using Avalonia.Styling;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Preferencia local de apariencia del equipo; no modifica la sesión ni los datos financieros.</summary>
public sealed class ServicioApariencia : IServicioApariencia
{
    private readonly string? _rutaArchivo;
    private readonly Func<bool?> _lectorTemaWindows;
    private bool _liberado;
    private IDisposable? _vigilanteSistema;
    private IPlatformSettings? _platformSettings;
    private SynchronizationContext? _contextoUi;

    /// <summary>Inicializa el servicio leyendo la preferencia guardada en el perfil local del usuario.</summary>
    public ServicioApariencia()
        : this(ObtenerRutaPorDefecto(), null)
    {
    }

    internal ServicioApariencia(string? rutaArchivo, Func<bool?>? lectorTemaWindows = null)
    {
        _rutaArchivo = string.IsNullOrWhiteSpace(rutaArchivo) ? null : rutaArchivo;
        _lectorTemaWindows = lectorTemaWindows ?? LeerTemaWindows;
        Modo = CargarModoInicial(_rutaArchivo);
    }

    /// <inheritdoc />
    public ModoApariencia Modo { get; private set; } = ModoApariencia.Claro;

    /// <inheritdoc />
    public void Aplicar()
    {
        if (_liberado || !AdaptadorUiAvalonia.EstaEnHiloUi)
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

        // Windows puede notificar cambios de acento sin actualizar el tema de aplicaciones.
        // Se consulta solo la preferencia local mientras la opción Sistema está activa.
        if (Modo == ModoApariencia.Sistema && OperatingSystem.IsWindows())
        {
            _vigilanteSistema ??= AdaptadorUiAvalonia.IniciarTemporizador(
                TimeSpan.FromSeconds(2),
                AlCumplirTemporizadorSistema);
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
        ObjectDisposedException.ThrowIf(_liberado, this);
        if (!Enum.IsDefined(modo))
        {
            throw new ArgumentOutOfRangeException(nameof(modo));
        }

        Modo = modo;
        Aplicar();
        if (_rutaArchivo is null)
        {
            return null;
        }

        try
        {
            ArchivoPreferencias.Guardar(_rutaArchivo, new PreferenciaApariencia(modo.ToString()));
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("No se pudo guardar la preferencia de apariencia: {0}", ex.Message);
            return "El tema se aplicó, pero no pudo guardarse para el próximo inicio.";
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_liberado)
        {
            return;
        }

        _liberado = true;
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
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SICAFIN",
            "apariencia.json");

    private static ModoApariencia CargarModoInicial(string? rutaArchivo)
    {
        if (rutaArchivo is null || !File.Exists(rutaArchivo))
        {
            return ModoApariencia.Claro;
        }

        try
        {
            var preferencia = JsonSerializer.Deserialize<PreferenciaApariencia>(File.ReadAllText(rutaArchivo));
            return ParsearModo(preferencia?.Modo ?? preferencia?.Mode);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning("No se pudo leer la preferencia de apariencia; se usará modo claro: {0}", ex.Message);
            return ModoApariencia.Claro;
        }
    }

    private static ModoApariencia ParsearModo(string? valor) =>
        valor?.Trim().ToUpperInvariant() switch
        {
            "OSCURO" or "DARK" => ModoApariencia.Oscuro,
            "SISTEMA" or "SYSTEM" => ModoApariencia.Sistema,
            _ => ModoApariencia.Claro,
        };

    private static bool? LeerTemaWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        return RegistroWindows.LeerAppsUsaTemaClaro();
    }

    private void AlCumplirTemporizadorSistema(object? sender, EventArgs e) => ActualizarTemaSistema();

    private void AlCambiarColoresSistema(object? sender, PlatformColorValues e) =>
        AdaptadorUiAvalonia.EjecutarEnContextoOActual(_contextoUi, ActualizarTemaSistema);

    private void ActualizarTemaSistema()
    {
        if (_liberado || Modo != ModoApariencia.Sistema)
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
            appsUsaTemaClaro = _lectorTemaWindows();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Trace.TraceWarning("No se pudo consultar el tema del sistema Windows: {0}", ex.Message);
        }

        return ResolverTemaSistema(appsUsaTemaClaro, _platformSettings?.GetColorValues().ThemeVariant);
    }

    private sealed record PreferenciaApariencia(string? Modo, string? Mode = null);

    private static class RegistroWindows
    {
        private const uint RrfRtRegDword = 0x00000010;
        private static readonly nint HkeyCurrentUser = unchecked((nint)0x80000001);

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

        internal static bool? LeerAppsUsaTemaClaro()
        {
            uint tamano = sizeof(uint);
            var codigo = RegGetValueW(
                HkeyCurrentUser,
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme",
                RrfRtRegDword,
                out _,
                out var valor,
                ref tamano);
            return codigo == 0 ? valor != 0 : null;
        }
    }
}
