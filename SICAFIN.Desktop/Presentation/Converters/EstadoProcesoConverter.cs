using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

public sealed class EstadoProcesoConverter : IValueConverter
{
    public static EstadoProcesoConverter Instance { get; } = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string) switch
    {
        "Ok" => "success",
        "Fallo" => "error",
        "EnCurso" => "pending",
        _ => "inactive"
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
