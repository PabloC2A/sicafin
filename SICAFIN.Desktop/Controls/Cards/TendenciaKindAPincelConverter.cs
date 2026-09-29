using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SICAFIN.Desktop.Controls.Cards;

/// <summary>
/// Color de la tendencia del KPI: buena (verde), mala (rojo), neutra (gris).
/// </summary>
public sealed class TendenciaKindAPincelConverter : IValueConverter
{
    public static TendenciaKindAPincelConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var kind = value as string;
        var (recurso, hex) = kind switch
        {
            "buena" => ("SuccessDarkColor", "#137333"),
            "mala" => ("ErrorTextColor", "#C5221F"),
            _ => ("TextSecondaryColor", "#5E7480"),
        };
        if (Avalonia.Application.Current?.TryGetResource(recurso, null, out var encontrado) == true
            && encontrado is IBrush pincel)
        {
            return pincel;
        }

        return new SolidColorBrush(Color.Parse(hex));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
