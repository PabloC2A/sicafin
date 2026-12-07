using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Conserva el día del calendario sin trasladarlo entre zonas horarias.</summary>
public sealed class FechaCalendarioConverter : IValueConverter
{
    /// <summary>Instancia compartida para enlaces XAML.</summary>
    public static FechaCalendarioConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value switch
        {
            DateTimeOffset fecha => fecha.Date,
            string iso when DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaIso)
                => fechaIso.ToDateTime(TimeOnly.MinValue),
            _ => null,
        };

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => targetType == typeof(string)
            ? (value is DateTime fechaIso ? fechaIso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty)
            : (value is DateTime fecha ? new DateTimeOffset(DateTime.SpecifyKind(fecha.Date, DateTimeKind.Unspecified), TimeSpan.Zero) : null);
}
