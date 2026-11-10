using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Traduce el estado técnico de un producto a texto y color semántico de presentación.
/// Mantiene una sola definición para ahorro, crédito y aportes.
/// </summary>
public sealed class EstadoProductoConverter : IValueConverter
{
    public static EstadoProductoConverter Instancia { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string estado = value as string ?? string.Empty;
        bool solicitaKind = string.Equals(parameter as string, "kind", StringComparison.OrdinalIgnoreCase);

        return estado switch
        {
            "SinHabilitar" => solicitaKind ? "warning" : "Sin habilitar",
            "Activo" => solicitaKind ? "active" : "Activo",
            "Desactivado" => solicitaKind ? "cancelled" : "Desactivado",
            _ => solicitaKind ? "inactive" : "Estado desconocido",
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
