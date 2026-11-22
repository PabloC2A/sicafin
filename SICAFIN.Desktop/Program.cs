using System;
using Avalonia;
using SICAFIN.Desktop.Bootstrap;

namespace SICAFIN.Desktop;

internal sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
        => RemoteCaja.ConfiguracionPuesto.Actual is not null
            ? BuildAvaloniaApp().StartWithClassicDesktopLifetime(args)
            : EjecutarArranque(args, iniciarAvaliaLifetime: static (services, a) =>
        {
            App.AsignarServicios(services);
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(a);
        });

    // hookContinuacionTest: seam EXCLUSIVO de pruebas automatizadas para observar
    // el BootstrapResult y verificar fail-fast. Nunca usar fuera de tests.
    // iniciarAvaliaLifetime: seam de lifetime (P3). null en tests → return 0 sin UI.
    internal static int EjecutarArranque(
        string[] args,
        Action<BootstrapResult>? hookContinuacionTest = null,
        string? rutaLogsOverride = null,
        Func<IServiceProvider, string[], int>? iniciarAvaliaLifetime = null)
    {
        BootstrapResult? bootstrap = null;
        try
        {
            bootstrap = Bootstrapper.Iniciar(args, rutaLogsOverride);
            hookContinuacionTest?.Invoke(bootstrap);

            if (iniciarAvaliaLifetime is null)
            {
                return 0;
            }

            // Puente temporal: App (adaptador Avalonia) consume el único root.
            App.AsignarServicios(bootstrap.Services);
            return iniciarAvaliaLifetime(bootstrap.Services, args);
        }
        catch (FatalBootstrapException ex)
        {
            // Mensaje del operador (sin secretos): clave faltante, entorno inválido, etc.
            Console.Error.WriteLine($"SICAFIN.Desktop: {ex.Message}");
            Console.Error.WriteLine("SICAFIN.Desktop: error fatal durante el arranque.");
            Console.Error.WriteLine($"Código de salida: {ex.ExitCode}");
            return ex.ExitCode;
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
            // Un solo dueño: lifetime regresó (o nunca existió) → quitar puente y
            // liberar Services → Logger → Configuration en orden determinista.
            App.RestablecerServicios();
            bootstrap?.Dispose();
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions { OverlayPopups = true })
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
