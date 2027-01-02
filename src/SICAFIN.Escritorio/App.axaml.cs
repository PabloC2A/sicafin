using System.Diagnostics;
using System.Security.Cryptography;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;

namespace SICAFIN.Escritorio;

/// <summary>Aplicación de escritorio; abre la ventana principal desde <see cref="Composicion"/>.</summary>
public sealed partial class App : Application
{
    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime escritorio)
        {
            escritorio.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Dispatcher.UIThread.UnhandledException += RegistrarExcepcionDispatcher;
            escritorio.Exit += (_, _) => Dispatcher.UIThread.UnhandledException -= RegistrarExcepcionDispatcher;
            Composicion? composicion = null;
            try
            {
                composicion = Composicion.CrearDesdeConfiguracion();
                composicion.Apariencia.Aplicar();
                escritorio.MainWindow = composicion.CrearVentanaPrincipal();
                var instancia = composicion;
                composicion = null;
                escritorio.Exit += (_, _) => instancia.Dispose();
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException or CryptographicException)
            {
                composicion?.Dispose();
                Trace.TraceError("No se pudo iniciar SICAFIN: {0}", ex.GetType().Name);
                escritorio.MainWindow = CrearVentanaErrorArranque(
                    "No se pudo iniciar SICAFIN. Revise la configuración de conexión, los certificados y los permisos de la carpeta de datos e intente nuevamente.",
                    () => escritorio.Shutdown(1));
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void RegistrarExcepcionDispatcher(object? sender, DispatcherUnhandledExceptionEventArgs args) =>
        Trace.TraceError("Excepción no controlada en el hilo de interfaz: {0}", args.Exception.GetType().Name);

    internal static Window CrearVentanaErrorArranque(string mensaje, Action alCerrar)
    {
        var ventana = new Window
        {
            Title = "SICAFIN · Error de configuración",
            Width = 540,
            Height = 240,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };

        var texto = new TextBlock
        {
            Text = mensaje,
            TextWrapping = TextWrapping.Wrap,
        };

        var boton = new Button
        {
            Content = "Cerrar",
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        boton.Click += (_, _) => ventana.Close();

        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
        };
        panel.Children.Add(texto);
        panel.Children.Add(boton);

        ventana.Content = panel;
        ventana.Opened += (_, _) => AdaptadorPantallaVentana.AplicarADialogo(
            ventana,
            anchoDeseadoDip: 540,
            altoDeseadoDip: 260,
            anchoMinimoDeseadoDip: 360,
            altoMinimoDeseadoDip: 200);
        ventana.Closed += (_, _) => alCerrar();
        return ventana;
    }
}
