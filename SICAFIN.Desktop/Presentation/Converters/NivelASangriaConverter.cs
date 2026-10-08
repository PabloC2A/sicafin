using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Converters;

/// <summary>
/// Sangría visual del plan de cuentas por nivel (Mifos: árbol contable).
/// Nivel 1 → sin sangría, cada nivel suma 16px a la izquierda.
/// </summary>
public sealed class NivelASangriaConverter : IValueConverter
{
    public static NivelASangriaConverter Instancia { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var nivel = value is int n ? n : 1;
        if (nivel < 1)
        {
            nivel = 1;
        }

        return new Thickness((nivel - 1) * 16, 0, 0, 0);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
