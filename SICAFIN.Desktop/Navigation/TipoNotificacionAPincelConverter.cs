using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Apariencia del toast por severidad. Parámetro: "Surface", "Borde" o
/// "Acento". Resuelve el token del tema y cae al hex si no hay aplicación
/// corriendo (tests).
/// </summary>
public sealed class TipoNotificacionAPincelConverter : IValueConverter
{
    public static TipoNotificacionAPincelConverter Instancia { get; } = new();

    private static (string Recurso, string Hex) Entrada(TipoNotificacion tipo, string rol) => (tipo, rol) switch
    {
        (TipoNotificacion.Exito, "Surface") => ("SuccessSurfaceColor", "#F0FDF4"),
        (TipoNotificacion.Exito, "Borde") => ("SuccessDarkColor", "#137333"),
        (TipoNotificacion.Exito, _) => ("SuccessDarkColor", "#137333"),
        (TipoNotificacion.Error, "Surface") => ("ErrorSurfaceColor", "#FEF2F2"),
        (TipoNotificacion.Error, "Borde") => ("ErrorBorderColor", "#D93025"),
        (TipoNotificacion.Error, _) => ("ErrorTextColor", "#C5221F"),
        (TipoNotificacion.Informacion, "Surface") => ("InfoSurfaceColor", "#E8F0FE"),
        (TipoNotificacion.Informacion, "Borde") => ("InfoColor", "#1A73E8"),
        (TipoNotificacion.Informacion, _) => ("InfoDarkColor", "#174EA6"),
        (TipoNotificacion.Advertencia, "Surface") => ("WarningSurfaceColor", "#FFFBEB"),
        (TipoNotificacion.Advertencia, "Borde") => ("WarningColor", "#D4A017"),
        _ => ("WarningTextColor", "#92400E"),
    };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not TipoNotificacion tipo)
        {
            return new SolidColorBrush(Color.Parse("#8FA5BC"));
        }

        var entrada = Entrada(tipo, parameter as string ?? "Acento");
        if (Avalonia.Application.Current?.TryGetResource(entrada.Recurso, null, out var recurso) == true
            && recurso is IBrush pincel)
        {
            return pincel;
        }

        return new SolidColorBrush(Color.Parse(entrada.Hex));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
