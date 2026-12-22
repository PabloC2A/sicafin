using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SICAFIN.Escritorio.Controles.Primitivos;

/// <summary>Resumen de una línea con el valor completo disponible para teclado asistido y ayuda emergente.</summary>
public sealed class TextoResumenLinea : SelectableTextBlock
{
    /// <summary>Aplica los valores institucionales del resumen.</summary>
    public TextoResumenLinea()
    {
        TextWrapping = TextWrapping.NoWrap;
        TextTrimming = TextTrimming.CharacterEllipsis;
        VerticalAlignment = VerticalAlignment.Center;
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(SelectableTextBlock);

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            SetCurrentValue(ToolTip.TipProperty, Text);
            SetCurrentValue(AutomationProperties.NameProperty, Text);
        }
    }
}
