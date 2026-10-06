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

    public static readonly StyledProperty<string> ValidationStateProperty = AvaloniaProperty.Register<WizardStep, string>(nameof(ValidationState), "");
    public string ValidationState { get => GetValue(ValidationStateProperty); set => SetValue(ValidationStateProperty, value); }
    public static readonly StyledProperty<string> SummaryProperty =
        AvaloniaProperty.Register<WizardStep, string>(nameof(Summary), string.Empty);
    public string Summary { get => GetValue(SummaryProperty); set => SetValue(SummaryProperty, value); }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
}
