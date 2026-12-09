using Avalonia;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Aísla el acceso a Dispatcher y tema de Avalonia para no inicializar
/// ni capturar <see cref="Dispatcher.UIThread"/> fuera de una sesión UI activa.
/// </summary>
internal static class AdaptadorUiAvalonia
{
    /// <summary>Solo verdadero dentro del hilo que ya ejecuta el bucle real de Avalonia.</summary>
    internal static bool EstaEnHiloUi =>
        SynchronizationContext.Current is AvaloniaSynchronizationContext
        && Application.Current is not null
        && Dispatcher.UIThread.CheckAccess();

    internal static SynchronizationContext? CapturarContextoUiSiActivo() =>
        EstaEnHiloUi ? SynchronizationContext.Current : null;

    internal static void EjecutarEnContextoOActual(SynchronizationContext? contextoUi, Action accion)
    {
        if (contextoUi is null || SynchronizationContext.Current == contextoUi)
        {
            accion();
            return;
        }

        contextoUi.Post(static estado => ((Action)estado!)(), accion);
    }

    internal static IPlatformSettings? ObtenerPlatformSettings(out SynchronizationContext? contextoUi)
    {
        contextoUi = CapturarContextoUiSiActivo();
        return contextoUi is not null ? Application.Current?.PlatformSettings : null;
    }

    internal static bool IntentarAplicarTema(ThemeVariant tema)
    {
        if (!EstaEnHiloUi || Application.Current is not { } app)
        {
            return false;
        }

        app.RequestedThemeVariant = tema;
        return true;
    }

    internal static bool IntentarActualizarTemaSiDistinto(ThemeVariant tema)
    {
        if (!EstaEnHiloUi || Application.Current is not { } app)
        {
            return false;
        }

        if (app.RequestedThemeVariant != tema)
        {
            app.RequestedThemeVariant = tema;
        }

        return true;
    }
}
