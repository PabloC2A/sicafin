using System;
using Avalonia;
using SICAFIN.Desktop.Bootstrap;

namespace SICAFIN.Desktop;

internal sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Prohibido pasar hook aquí: hookContinuacionTest es exclusivo de pruebas.
        // El lifetime de Avalonia lo integra Fase 8; Main nunca lo inicia.
        return EjecutarArranque(args);
    }

    // hookContinuacionTest: seam EXCLUSIVO de pruebas automatizadas para observar
    // el BootstrapResult y verificar fail-fast. Nunca usar fuera de tests.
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
            // Un solo dueño del flush y de la disposición determinista en orden Services -> Logger -> Configuration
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
