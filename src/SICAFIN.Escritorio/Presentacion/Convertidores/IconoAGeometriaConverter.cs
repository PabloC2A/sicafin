using System.Globalization;
using Avalonia.Data.Converters;
using SICAFIN.Escritorio.Controles.Primitivos;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Convierte un valor <see cref="IconoSicafin"/> en su <see cref="Avalonia.Media.Geometry"/> para <see cref="Avalonia.Controls.PathIcon"/>.</summary>
public sealed class IconoAGeometriaConverter : IValueConverter
{
    /// <summary>Instancia compartida del convertidor.</summary>
    public static IconoAGeometriaConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IconoSicafin icono ? IconosSicafin.ObtenerGeometria(icono) : null;

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
