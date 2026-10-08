using System.Globalization;
using System;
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
        var (recurso, hex) = (value as string) switch
        {
            "buena" => ("SuccessDarkColor", "#137333"),
            "mala" => ("ErrorTextColor", "#C5221F"),
            _ => ("TextSecondaryColor", "#5E7480"),
        };
        return SICAFIN.Desktop.Presentation.Converters.PincelTema.Resolver(recurso, hex);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
