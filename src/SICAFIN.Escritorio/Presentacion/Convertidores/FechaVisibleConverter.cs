using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Presenta fechas e instantes y normaliza la entrada de texto para el contrato.</summary>
public sealed class FechaVisibleConverter : IValueConverter
{
    /// <summary>Instancia compartida por las vistas de escritorio.</summary>
    public static FechaVisibleConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        FechaVisible.Formatear(value);

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            string texto when parameter is "InstanteUtc" => FechaVisible.AInstanteIso(texto),
            string texto => FechaVisible.AFechaIso(texto),
            _ => string.Empty,
        };
}
