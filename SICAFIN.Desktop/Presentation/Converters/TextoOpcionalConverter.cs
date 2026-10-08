using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>Muestra una raya para datos de texto ausentes, sin alterar el dato original.</summary>
public sealed class TextoOpcionalConverter : IValueConverter
{
    public static TextoOpcionalConverter Instancia { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string texto && !string.IsNullOrWhiteSpace(texto) ? texto : "—";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
