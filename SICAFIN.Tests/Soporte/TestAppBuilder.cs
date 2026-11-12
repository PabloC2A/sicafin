using System;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Headless;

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

    public static void Ejecutar(Action accion)
        => Sesion.Value.Dispatch(accion, CancellationToken.None).GetAwaiter().GetResult();

    public static async System.Threading.Tasks.Task EjecutarAsync(Func<System.Threading.Tasks.Task> accion)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await Sesion.Value.Dispatch(async () => { await accion(); return true; }, timeout.Token);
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
