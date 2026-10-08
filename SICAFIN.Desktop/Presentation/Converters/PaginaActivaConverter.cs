using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>Compara el número de un botón con la página activa del paginador.</summary>
public sealed class PaginaActivaConverter : IMultiValueConverter
{
    public static PaginaActivaConverter Instancia { get; } = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        => values.Count == 2 && values[0] is int page && values[1] is int current && page == current;
}
