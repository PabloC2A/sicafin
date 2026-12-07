using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using SICAFIN.Escritorio.Controles.Primitivos;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Convierte el nombre de módulo de una pantalla en una geometría vectorial institucional.</summary>
public sealed class ModuloAIconoConverter : IValueConverter
{
    /// <summary>Instancia compartida del convertidor.</summary>
    public static ModuloAIconoConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var icono = ResolverIcono(value as string);
        return IconosSicafin.ObtenerGeometria(icono);
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static IconoSicafin ResolverIcono(string? modulo)
    {
        if (string.IsNullOrWhiteSpace(modulo))
        {
            return IconoSicafin.Documento;
        }

        if (modulo.Contains("instituci", StringComparison.OrdinalIgnoreCase))
        {
            return IconoSicafin.Institucion;
        }

        if (modulo.Contains("seguridad", StringComparison.OrdinalIgnoreCase)
            || modulo.Contains("acceso", StringComparison.OrdinalIgnoreCase))
        {
            return IconoSicafin.Seguridad;
        }

        if (modulo.Contains("socio", StringComparison.OrdinalIgnoreCase)
            || modulo.Contains("persona", StringComparison.OrdinalIgnoreCase))
        {
            return IconoSicafin.Personas;
        }

        if (modulo.Contains("contabil", StringComparison.OrdinalIgnoreCase))
        {
            return IconoSicafin.Contabilidad;
        }

        if (modulo.Contains("admin", StringComparison.OrdinalIgnoreCase)
            || modulo.Contains("catálogo", StringComparison.OrdinalIgnoreCase)
            || modulo.Contains("catalogo", StringComparison.OrdinalIgnoreCase))
        {
            return IconoSicafin.Configuracion;
        }

        return IconoSicafin.Documento;
    }
}
