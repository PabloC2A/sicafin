using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Altura de barra: valores [valor, máximo], parámetro altura máxima en px.
/// </summary>
public sealed class ProporcionConverter : IMultiValueConverter
{
    public static ProporcionConverter Instancia { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 2
            || !TryDoble(values[0], out var valor)
            || !TryDoble(values[1], out var maximo)
            || maximo <= 0
            || !TryDoble(parameter, out var alturaMaxima))
        {
            return 0.0;
        }

        return Math.Max(4, valor / maximo * alturaMaxima);
    }

    private static bool TryDoble(object? value, out double resultado)
    {
        if (value is double d)
        {
            resultado = d;
            return true;
        }

        if (value is string texto)
        {
            return double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out resultado);
        }

        resultado = 0;
        return value is IConvertible && double.TryParse(System.Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out resultado);
    }
}
