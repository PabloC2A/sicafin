using System;
using System.Collections;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Colección nula o vacía → true. Para mostrar estados vacíos dignos
/// en gráficos y listas sin code-behind.
/// </summary>
public sealed class ColeccionVaciaConverter : IValueConverter
{
    public static ColeccionVaciaConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is ICollection coleccion)
        {
            return coleccion.Count == 0;
        }

        if (value is IEnumerable enumerable)
        {
            return !enumerable.GetEnumerator().MoveNext();
        }

        return true;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
