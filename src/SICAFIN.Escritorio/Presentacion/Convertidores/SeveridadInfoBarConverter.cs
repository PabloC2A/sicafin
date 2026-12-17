using System.Globalization;
using Avalonia.Data.Converters;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Traduce el tipo de aviso operativo o una marca de advertencia a la severidad de <see cref="FAInfoBar"/>.</summary>
public sealed class SeveridadInfoBarConverter : IValueConverter
{
    /// <summary>Instancia compartida para enlaces XAML.</summary>
    public static SeveridadInfoBarConverter Instancia { get; } = new();

    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value switch
        {
            TipoNotificacion.Error => FAInfoBarSeverity.Error,
            TipoNotificacion.Advertencia => FAInfoBarSeverity.Warning,
            TipoNotificacion.Exito => FAInfoBarSeverity.Success,
            bool advertencia => advertencia ? FAInfoBarSeverity.Warning : FAInfoBarSeverity.Informational,
            _ => FAInfoBarSeverity.Informational,
        };

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
