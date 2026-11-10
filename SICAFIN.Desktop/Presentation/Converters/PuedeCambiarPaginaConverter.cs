using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>Indica si existe una página en la dirección solicitada.</summary>
public sealed class PuedeCambiarPaginaConverter : IMultiValueConverter
{
    public static PuedeCambiarPaginaConverter Instancia { get; } = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count is < 2 or > 3 || values[0] is not int actual || values[1] is not int total || actual < 1 || total < 1)
            return false;
        if (values.Count == 3 && values[2] is not false) return false;

        return parameter switch
        {
            "Anterior" => actual > 1,
            "Siguiente" => actual < total,
            _ => false,
        };
    }
}
