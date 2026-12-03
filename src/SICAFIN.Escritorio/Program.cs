using Avalonia;

namespace SICAFIN.Escritorio;

/// <summary>Arranque de <c>SICAFIN.Escritorio</c> (ADR-002).</summary>
public static class Program
{
    /// <summary>Punto de entrada del ejecutable.</summary>
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>Configuración de Avalonia; la usa también el diseñador.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
