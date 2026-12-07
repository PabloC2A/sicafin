using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Compara el número de un botón con la página activa del paginador.</summary>
public sealed class PaginaActivaConverter : IMultiValueConverter
{
    /// <summary>Instancia compartida para enlaces XAML.</summary>
    public static PaginaActivaConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        => values is [int pagina, int actual] && pagina == actual;
}
