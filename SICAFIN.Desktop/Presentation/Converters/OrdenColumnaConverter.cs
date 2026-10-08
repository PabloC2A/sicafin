using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Visibilidad de las flechas de orden en los encabezados entity-list.
/// Parámetro "Columna:Asc" o "Columna:Desc"; valores [ColumnaOrden, OrdenAscendente].
/// </summary>
public sealed class OrdenColumnaConverter : IMultiValueConverter
{
    public static OrdenColumnaConverter Instancia { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (parameter is not string texto || values.Count < 2)
        {
            return false;
        }

        var partes = texto.Split(':');
        if (partes.Length != 2)
        {
            return false;
        }

        var columnaActiva = string.Equals(values[0] as string, partes[0], StringComparison.Ordinal);
        var ascendente = values[1] is true;
        var quiereAsc = string.Equals(partes[1], "Asc", StringComparison.OrdinalIgnoreCase);
        return columnaActiva && ascendente == quiereAsc;
    }
}
