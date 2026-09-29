using Avalonia.Media;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Resolución de colores del tema en un solo lugar: busca el recurso y cae
/// al hex de la paleta si no hay aplicación corriendo (tests).
/// Cambiar el gris neutro o la lógica aquí aplica a todos los converters.
/// </summary>
public static class PincelTema
{
    public const string GrisNeutroHex = "#8FA5BC";

    public static IBrush Resolver(string recurso, string hexAlternativo)
    {
        if (Avalonia.Application.Current?.TryGetResource(recurso, null, out var encontrado) == true
            && encontrado is IBrush pincel)
        {
            return pincel;
        }

        return DesdeHex(hexAlternativo) ?? Neutro();
    }

    public static IBrush Neutro() => new SolidColorBrush(Color.Parse(GrisNeutroHex));

    public static IBrush? DesdeHex(string? hex)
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
            // hex inválido: null para que el llamador caiga al neutro.
            return null;
        }
    }
}
