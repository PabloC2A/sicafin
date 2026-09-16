using System;
using Avalonia;
using SICAFIN.Desktop.Bootstrap;

namespace SICAFIN.Desktop;

internal sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        return EjecutarArranque(args);
    }

    internal static int EjecutarArranque(string[] args, Action<BootstrapResult>? hookContinuacionTest = null)
    {
        try
        {
            using var bootstrap = Bootstrapper.Iniciar(args);
            hookContinuacionTest?.Invoke(bootstrap);
            return 0;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("SICAFIN.Desktop: error fatal durante el arranque.");
            Console.Error.WriteLine("Código de salida: 1");
            return 1;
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
