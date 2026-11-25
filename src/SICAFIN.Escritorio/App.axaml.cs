using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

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
            var composicion = new Composicion();
            escritorio.MainWindow = composicion.CrearVentanaPrincipal();
            escritorio.Exit += (_, _) => composicion.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
