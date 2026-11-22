using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Views;
using AvaloniaApplication = Avalonia.Application;

namespace SICAFIN.Desktop;

/// <summary>
/// Adaptador Avalonia del único Composition Root (Bootstrapper/Program).
/// No construye contenedores ni siembra BD: solo consume App.Servicios
/// (puente temporal asignado por Program) y arma la ventana + RootNavigator.
/// </summary>
public sealed partial class App : AvaloniaApplication
{
    /// <summary>
    /// Puente temporal App/RootNavigator (decisión P0). Nada más debe leerlo.
    /// null fuera del lifetime de escritorio.
    /// </summary>
    public static IServiceProvider? Servicios { get; private set; }

    public static void AsignarServicios(IServiceProvider servicios)
        => Servicios = servicios ?? throw new ArgumentNullException(nameof(servicios));

    public static void RestablecerServicios()
        => Servicios = null;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (RemoteCaja.ConfiguracionPuesto.Actual is { } puesto
            && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime remoteDesktop)
        {
            remoteDesktop.MainWindow = new RemoteCaja.VentanaCajaRemota(puesto);
            base.OnFrameworkInitializationCompleted();
            return;
        }

        var root = Servicios
            ?? throw new InvalidOperationException(
                "App.Servicios no está asignado. El lifetime debe iniciarse desde Program.EjecutarArranque.");

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            root.GetRequiredService<Services.IServicioApariencia>().Aplicar();
            var window = new Window
            {
                Width = 1280,
                Height = 720,
                MinWidth = 1024,
                MinHeight = 700,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Title = "SICAFIN",
                Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://SICAFIN.Desktop/Assets/Logos/SicafinIcono.ico")))
            };

            // RootNavigator es dueño de LoginScope + SessionScope y se
            // suscribe a Closed para liberar ambos scopes de forma determinista.
            var navigator = new RootNavigator(window, root);
            window.Closed += (_, _) => navigator.Dispose();
            navigator.ShowLogin();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
