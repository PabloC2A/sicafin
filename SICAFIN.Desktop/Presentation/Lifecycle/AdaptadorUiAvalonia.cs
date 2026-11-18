using System;
using System.Threading;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>
/// Aísla el acceso a Dispatcher, temporizadores y tema de Avalonia para no inicializar
/// ni capturar Dispatcher.UIThread fuera de una ventana o sesión headless activa.
/// </summary>
internal static class AdaptadorUiAvalonia
{
    /// <summary>Solo verdadero dentro del hilo que ya ejecuta el bucle real de Avalonia.</summary>
    internal static bool EstaEnHiloUi =>
        SynchronizationContext.Current is AvaloniaSynchronizationContext
        && Avalonia.Application.Current is not null
        && Dispatcher.UIThread.CheckAccess();

    internal static SynchronizationContext? CapturarContextoUiSiActivo()
        => EstaEnHiloUi ? SynchronizationContext.Current : null;

    internal static void EjecutarEnContextoOActual(SynchronizationContext? contextoUi, Action accion)
    {
        if (contextoUi is null || SynchronizationContext.Current == contextoUi)
        {
            accion();
            return;
        }

        contextoUi.Post(static estado => ((Action)estado!)(), accion);
    }

    internal static bool IntentarPostearSegundoPlano(Action accion)
    {
        if (!EstaEnHiloUi)
            return false;

        Dispatcher.UIThread.Post(accion, DispatcherPriority.Background);
        return true;
    }

    internal static IDisposable? IniciarTemporizador(TimeSpan intervalo, EventHandler alCumplir)
    {
        if (!EstaEnHiloUi)
            return null;

        var temporizador = new DispatcherTimer { Interval = intervalo };
        temporizador.Tick += alCumplir;
        temporizador.Start();
        return new SuscripcionTemporizador(temporizador, alCumplir);
    }

    internal static IPlatformSettings? ObtenerPlatformSettings(out SynchronizationContext? contextoUi)
    {
        contextoUi = CapturarContextoUiSiActivo();
        return contextoUi is not null ? Avalonia.Application.Current?.PlatformSettings : null;
    }

    internal static bool IntentarAplicarTema(ThemeVariant tema)
    {
        if (!EstaEnHiloUi || Avalonia.Application.Current is not { } app)
            return false;

        app.RequestedThemeVariant = tema;
        return true;
    }

    internal static bool IntentarActualizarTemaSiDistinto(ThemeVariant tema)
    {
        if (!EstaEnHiloUi || Avalonia.Application.Current is not { } app)
            return false;

        if (app.RequestedThemeVariant != tema)
            app.RequestedThemeVariant = tema;
        return true;
    }

    internal static void AplicarRecurso(string clave, object valor)
    {
        if (EstaEnHiloUi && Avalonia.Application.Current is { } app)
        {
            app.Resources[clave] = valor;
        }
    }

    private sealed class SuscripcionTemporizador(DispatcherTimer temporizador, EventHandler alCumplir) : IDisposable
    {
        public void Dispose()
        {
            temporizador.Stop();
            temporizador.Tick -= alCumplir;
        }
    }
}
