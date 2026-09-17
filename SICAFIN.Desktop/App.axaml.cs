using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Navigation.Services;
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
    public static IServiceProvider ServiceProvider => Servicios;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<SesionActual>();
        servicios.AddTransient<ViewModels.Seguridad.LoginViewModel>();
        servicios.AddTransient<ViewModels.Home.HomeViewModel>();
        servicios.AddTransient<ViewModels.Reportes.ReportesViewModel>();
        servicios.AddTransient<ViewModels.Navigation.SociosLandingViewModel>();
        servicios.AddTransient<ViewModels.Navigation.CreditosLandingViewModel>();
        servicios.AddTransient<ViewModels.Navigation.CaptacionesLandingViewModel>();
        servicios.AddTransient<ViewModels.Navigation.CajaLandingViewModel>();
        servicios.AddTransient<ViewModels.Navigation.ContabilidadLandingViewModel>();
        servicios.AddTransient<ViewModels.Navigation.AdminLandingViewModel>();
        servicios.AddTransient<ViewModels.Socios.SociosListViewModel>();
        servicios.AddTransient<ViewModels.Socios.SocioFichaViewModel>();
        servicios.AddTransient<ViewModels.Socios.SocioRegistroViewModel>();
        servicios.AddTransient<ViewModels.Socios.SocioEditarViewModel>();
        servicios.AddTransient<ViewModels.Personal.PersonalViewModel>();        servicios.AddTransient<ViewModels.Creditos.CreditoFichaViewModel>();
        servicios.AddTransient<ViewModels.Creditos.CreditoSolicitudViewModel>();
        servicios.AddTransient<ViewModels.Creditos.CreditoCobranzaViewModel>();
        servicios.AddTransient<ViewModels.Creditos.CreditoAprobacionViewModel>();
        servicios.AddTransient<ViewModels.Creditos.CreditoCarteraViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Ahorros.AhorroAperturaViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Aportes.AporteFichaViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Aportes.AporteAperturaViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Aportes.AporteCompraViewModel>();
        servicios.AddTransient<ViewModels.Captaciones.Aportes.AporteMantenimientoViewModel>();
        servicios.AddTransient<ViewModels.Configuracion.Productos.ProductosViewModel>();
        servicios.AddTransient<ViewModels.Configuracion.Sucursales.SucursalesViewModel>();
        servicios.AddTransient<ViewModels.Contabilidad.LibroDiarioViewModel>();
        servicios.AddTransient<ViewModels.Contabilidad.BalanceViewModel>();
        servicios.AddTransient<ViewModels.Contabilidad.AsientoManualViewModel>();
        servicios.AddTransient<ViewModels.Contabilidad.PeriodoContableViewModel>();
        servicios.AddTransient<ViewModels.Contabilidad.PlanCuentasViewModel>();
        servicios.AddTransient<ViewModels.Seguridad.UsuariosViewModel>();
        servicios.AddTransient<ViewModels.Seguridad.RolesViewModel>();
        servicios.AddTransient<ViewModels.Seguridad.ClaveViewModel>();
        servicios.AddTransient<ViewModels.Ventanilla.VentanillaViewModel>();
        servicios.AddTransient<ViewModels.Ventanilla.CajaAperturaViewModel>();
        servicios.AddTransient<ViewModels.Ventanilla.CajaArqueoViewModel>();
        servicios.AddTransient<ViewModels.Ventanilla.CajaHistorialViewModel>();
        servicios.AddTransient<ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel>();
        servicios.AddTransient<ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>();
        servicios.AddSingleton<IServiceProvider>(sp => sp);
        servicios.AgregarInfraestructura(RutaBaseDatos.Predeterminada());
        Servicios = servicios.BuildServiceProvider();

        // Inicialización de base de datos
        try
        {
            using var scope = Servicios.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            InicializadorBaseDatos.InicializarAsync(ctx, "admin123", default,
                Servicios.GetRequiredService<ICifradorClaves>()).GetAwaiter().GetResult();
        }
        catch { /* El login mostrará el error de fondo */ }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Window
            {
                Width = 1280,
                Height = 720,
                MinWidth = 1024,
                MinHeight = 700,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Title = "SICAFIN",
                Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://SICAFIN.Desktop/Assets/Logos/Sicafin.ico")))
            };

            new RootNavigator(window).ShowLogin();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
