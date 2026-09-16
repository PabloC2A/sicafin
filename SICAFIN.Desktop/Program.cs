using System;
using Avalonia;
using SICAFIN.Desktop.Bootstrap;

namespace SICAFIN.Desktop;

internal sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        return EjecutarArranque(args, _ => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args));
    }

    internal static int EjecutarArranque(
        string[] args,
        Action<BootstrapResult>? hookContinuacionTest = null,
        string? rutaLogsOverride = null)
    {
        BootstrapResult? bootstrap = null;
        try
        {
            bootstrap = Bootstrapper.Iniciar(args, rutaLogsOverride);
            hookContinuacionTest?.Invoke(bootstrap);
            return 0;
        }
        catch (Exception ex)
        {
            // Estado B: si el logger ya fue adquirido, registrar el fallo fatal
            bootstrap?.Logger.Fatal(ex, "Fallo crítico no recuperable durante el ciclo de vida de la aplicación.");

            // Stderr seguro sin trazas sensibles ni secretos
            Console.Error.WriteLine("SICAFIN.Desktop: error fatal durante el arranque.");
            Console.Error.WriteLine("Código de salida: 1");
            return 1;
        }
        finally
        {
            // Un solo dueño del flush y de la disposición determinista en orden Logger -> Configuration
            bootstrap?.Dispose();
        }
    }

    // Preservado sin modificación para el futuro arranque de Avalonia; fuera del flujo de arranque técnico.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
