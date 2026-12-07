using System.Globalization;
using Avalonia.Data.Converters;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Resuelve superficie, borde y color de acento para la notificación flotante según su severidad.</summary>
public sealed class TipoNotificacionAPincelConverter : IValueConverter
{
    /// <summary>Instancia compartida para enlaces XAML.</summary>
    public static TipoNotificacionAPincelConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not TipoNotificacion tipo)
        {
            return PincelTema.Neutro();
        }

        var rol = parameter as string ?? "Acento";
        var (recurso, hex) = Entrada(tipo, rol);
        return PincelTema.Resolver(recurso, hex);
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static (string Recurso, string Hex) Entrada(TipoNotificacion tipo, string rol) => (tipo, rol) switch
    {
        (TipoNotificacion.Exito, "Superficie") => ("ColorSuperficieExito", "#F0FDF4"),
        (TipoNotificacion.Exito, "Borde") => ("ColorExitoOscuro", "#137333"),
        (TipoNotificacion.Exito, _) => ("ColorExitoOscuro", "#137333"),
        (TipoNotificacion.Error, "Superficie") => ("ColorSuperficieError", "#FEF2F2"),
        (TipoNotificacion.Error, "Borde") => ("ColorBordeError", "#D93025"),
        (TipoNotificacion.Error, _) => ("ColorTextoError", "#C5221F"),
        (TipoNotificacion.Informacion, "Superficie") => ("ColorSuperficieInfo", "#E8F0FE"),
        (TipoNotificacion.Informacion, "Borde") => ("ColorInfo", "#1A73E8"),
        (TipoNotificacion.Informacion, _) => ("ColorInfoOscuro", "#174EA6"),
        (TipoNotificacion.Advertencia, "Superficie") => ("ColorSuperficieAdvertencia", "#FFFBEB"),
        (TipoNotificacion.Advertencia, "Borde") => ("ColorAdvertencia", "#D4A017"),
        _ => ("ColorTextoAdvertencia", "#92400E"),
    };
}
