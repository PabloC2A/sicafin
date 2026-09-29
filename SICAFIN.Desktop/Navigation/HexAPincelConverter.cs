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
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                return new SolidColorBrush(Color.Parse(hex));
            }
            catch (FormatException)
            {
                // hex inválido: cae al gris neutro en vez de romper la vista.
            }
        }

        return new SolidColorBrush(Color.Parse("#8FA5BC"));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
