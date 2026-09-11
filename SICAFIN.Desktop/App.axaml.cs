using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using System.Linq;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels;
using SICAFIN.Desktop.Views;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
using AvaloniaApplication = Avalonia.Application;

namespace SICAFIN.Desktop;

public partial class App : AvaloniaApplication
{
    public static IServiceProvider Servicios { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<SesionActual>();
        servicios.AddSingleton<Navegacion>();
        servicios.AddTransient<LoginViewModel>();
        servicios.AddTransient<DashboardViewModel>();
        servicios.AddTransient<ClientesViewModel>();
        servicios.AddTransient<CreditosViewModel>();
        servicios.AddTransient<AhorrosViewModel>();
        servicios.AddTransient<AportesViewModel>();
        servicios.AddTransient<ContabilidadViewModel>();
        servicios.AddTransient<SeguridadViewModel>();
        servicios.AddTransient<TurnoViewModel>();
        servicios.AddTransient<MainWindowViewModel>();
        servicios.AddSingleton<IServiceProvider>(sp => sp);
        servicios.AgregarInfraestructura(RutaBaseDatos.Predeterminada());
        Servicios = servicios.BuildServiceProvider();

        // Libro listo al abrir ventanilla (idempotente, WAL, seeds).
        try
        {
            using var scope = Servicios.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            InicializadorBaseDatos.InicializarAsync(ctx, "admin123", default,
                Servicios.GetRequiredService<ICifradorClaves>()).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex.Message.Contains("SICAFIN_DB_KEY"))
        {
            /* La clave de cifrado no está configurada; el login mostrará el error */
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SICAFIN] Error al inicializar base de datos: {ex.Message}");
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Servicios.GetRequiredService<MainWindowViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
