using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Iniciales para el avatar de las filas entity-list (Mifos: avatar 32px con
/// iniciales). "María Pérez" → "MP", "Juan" → "J", vacío → "?".
/// </summary>
public sealed class InicialesConverter : IValueConverter
{
    public static InicialesConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string nombre || string.IsNullOrWhiteSpace(nombre))
        {
            return "?";
        }

        var partes = nombre.Split([' ', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0)
        {
            return "?";
        }

        var primera = char.ToUpper(partes[0][0], culture);
        if (partes.Length == 1)
        {
            return primera.ToString(culture);
        }

        return string.Concat(primera, char.ToUpper(partes[1][0], culture));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
