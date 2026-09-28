using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Wizard;

/// <summary>
/// Paso de <see cref="StepperWizard"/>. Contenedor sin visual propio;
/// el contenido XAML declarado dentro se muestra cuando el paso está activo.
/// </summary>
public sealed class WizardStep : ContentControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<WizardStep, string>(nameof(Title), string.Empty);

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
}
