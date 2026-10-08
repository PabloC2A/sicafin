using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Pasa el valor salvo nulo, que se convierte en <see cref="Avalonia.UnsetValue"/>
/// para que la propiedad herede (ej.: Foreground del icono en IconLabel).
/// Sin esto, bindear un brush nulo pinta negro/transparente en vez de heredar
/// y los iconos desaparecen (barra oscura y tabs).
/// </summary>
public sealed class NuloAPorDefectoConverter : IValueConverter
{
    public static NuloAPorDefectoConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value ?? Avalonia.AvaloniaProperty.UnsetValue;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
