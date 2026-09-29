using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Color del rail lateral de severidad de las filas entity-list según el estado
/// (Mifos: rail 4px + row-state-*). Resuelve el token del tema y cae al hex
/// de la paleta si no hay aplicación corriendo (tests).
/// </summary>
public sealed class EstadoARailConverter : IValueConverter
{
    public static EstadoARailConverter Instancia { get; } = new();

    private static readonly Dictionary<string, (string Recurso, string Hex)> Mapa = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Activo"] = ("SuccessColor", "#2E8B57"),
        ["Pendiente"] = ("InfoColor", "#1A73E8"),
        ["Suspendido"] = ("WarningColor", "#D4A017"),
        ["Rechazado"] = ("ErrorColor", "#B42318"),
        ["Vencido"] = ("ErrorColor", "#B42318"),
        ["EnMora"] = ("ErrorColor", "#B42318"),
        ["Mora"] = ("ErrorColor", "#B42318"),
    };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var estado = value as string;
        if (estado is not null && Mapa.TryGetValue(estado, out var entrada))
        {
            return PincelTema.Resolver(entrada.Recurso, entrada.Hex);
        }

        return PincelTema.Neutro();
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
