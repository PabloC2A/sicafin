using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;

namespace SICAFIN.Tests.Soporte;

/// <summary>
/// Aplicación headless neutra (NO SICAFIN.Desktop.App): evita exigir
/// App.Servicios en el previewer/lifetime de pruebas de UI.
/// </summary>
public sealed class TestApp : Avalonia.Application
{
    public override void Initialize()
    {
        DataTemplates.Add(new SICAFIN.Desktop.ViewLocator());
        Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://SICAFIN.Desktop/Themes/Theme.axaml"))
        {
            Source = new Uri("avares://SICAFIN.Desktop/Themes/Theme.axaml")
        });
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml"))
        {
            Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
        });
        Styles.Add(new Material.Icons.Avalonia.MaterialIconStyles(null));
    }

    /// <summary>Punto de entrada que usa <see cref="HeadlessUnitTestSession"/>.</summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>
/// Sesión headless única con su propio hilo de UI. Avalonia ata los controles al
/// hilo que los crea y xUnit corre cada test en un hilo distinto: todo trabajo
/// con controles se despacha aquí para no depender del orden de los tests.
/// Compatible con xunit v2 (el paquete Avalonia.Headless.XUnit trae v3).
/// </summary>
internal static class HeadlessAvalonia
{
    private static readonly Lazy<HeadlessUnitTestSession> Sesion = new(
        () => HeadlessUnitTestSession.StartNew(typeof(TestApp), AvaloniaTestIsolationLevel.PerAssembly));
    private static readonly SemaphoreSlim Compuerta = new(1, 1);
    private static int _hiloUiId;

    public static void Ejecutar(Action accion)
    {
        if (Environment.CurrentManagedThreadId == Volatile.Read(ref _hiloUiId))
        {
            accion();
            return;
        }

        Compuerta.Wait();
        try
        {
            // No pasar un CancellationToken cancelable a DispatchCore: si expira durante
            // PushFrame, Avalonia.Headless llama task.GetAwaiter().GetResult() en el hilo UI.
            Sesion.Value.Dispatch(() =>
            {
                Volatile.Write(ref _hiloUiId, Environment.CurrentManagedThreadId);
                var temaPrevio = Avalonia.Application.Current?.RequestedThemeVariant;
                try
                {
                    accion();
                }
                finally
                {
                    LimpiarEstadoUi(temaPrevio);
                }
            }, CancellationToken.None).GetAwaiter().GetResult();
        }
        finally
        {
            Compuerta.Release();
        }
    }

    public static async Task EjecutarAsync(Func<Task> accion)
    {
        if (Environment.CurrentManagedThreadId == Volatile.Read(ref _hiloUiId))
        {
            await accion();
            return;
        }

        await Compuerta.WaitAsync().ConfigureAwait(false);
        try
        {
            var externo = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = Sesion.Value.Dispatch(async () =>
            {
                Volatile.Write(ref _hiloUiId, Environment.CurrentManagedThreadId);
                var temaPrevio = Avalonia.Application.Current?.RequestedThemeVariant;
                try
                {
                    await accion();
                    return true;
                }
                finally
                {
                    LimpiarEstadoUi(temaPrevio);
                }
            }, CancellationToken.None).ContinueWith(t =>
            {
                if (t.IsFaulted)
                    externo.TrySetException(t.Exception!.InnerExceptions);
                else if (t.IsCanceled)
                    externo.TrySetCanceled();
                else
                    externo.TrySetResult(true);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

            // Fuerza la continuación fuera del hilo único de UI para no autodeadlockear Dispatch().
            await externo.Task.ConfigureAwait(false);
        }
        finally
        {
            Compuerta.Release();
        }
    }

    private static void LimpiarEstadoUi(ThemeVariant? temaPrevio)
    {
        try
        {
            Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
        }
        finally
        {
            if (Avalonia.Application.Current is { } app)
            {
                app.RequestedThemeVariant = temaPrevio;
            }
        }
    }
}

internal static class RepoRoot
{
    public static string Encontrar()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SICAFIN.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new InvalidOperationException("No se encontró SICAFIN.sln desde " + AppContext.BaseDirectory);
    }
}
