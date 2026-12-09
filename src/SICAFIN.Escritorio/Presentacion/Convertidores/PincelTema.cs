using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SICAFIN.Escritorio.Presentacion.Convertidores;

/// <summary>Resuelve pinceles desde los recursos del tema con respaldo hexadecimal para pruebas.</summary>
public static class PincelTema
{
    private const string GrisNeutroHex = "#5E7480";

    /// <summary>Busca un recurso de pincel en el tema actual o crea un pincel desde hexadecimal.</summary>
    public static IBrush Resolver(string recurso, string hexAlternativo)
    {
        if (Application.Current?.TryFindResource(recurso, Application.Current.ActualThemeVariant, out var encontrado) == true
            && encontrado is IBrush pincel)
        {
            return pincel;
        }

        return DesdeHex(hexAlternativo) ?? Neutro();
    }

    /// <summary>Devuelve el pincel neutro predeterminado.</summary>
    public static IBrush Neutro() => new SolidColorBrush(Color.Parse(GrisNeutroHex));

    private static SolidColorBrush? DesdeHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return null;
        }

        try
        {
            return new SolidColorBrush(Color.Parse(hex));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
