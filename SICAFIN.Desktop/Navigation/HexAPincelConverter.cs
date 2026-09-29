using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Hex de la paleta ("#2E8B57") → SolidColorBrush. Para pintar segmentos
/// y barras del tablero con los colores que asigna el ViewModel.
/// </summary>
public sealed class HexAPincelConverter : IValueConverter
{
    public static HexAPincelConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return PincelTema.DesdeHex(value as string) ?? PincelTema.Neutro();
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
