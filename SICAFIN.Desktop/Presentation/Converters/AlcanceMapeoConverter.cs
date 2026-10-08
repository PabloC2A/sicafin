using System;
using System.Globalization;
using Avalonia.Data.Converters;
namespace SICAFIN.Desktop.Presentation.Converters;
public sealed class AlcanceMapeoConverter : IValueConverter
{
    public static AlcanceMapeoConverter Instancia { get; } = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var especifico = value is Guid id && id != Guid.Empty;
        return parameter is "Detalle" ? (especifico ? $"Identificador del producto: {value}" : "Aplica a todos los productos") : (especifico ? "Producto específico" : "Todos los productos");
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
