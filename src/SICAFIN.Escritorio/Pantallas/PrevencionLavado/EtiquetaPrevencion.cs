using System.Globalization;

namespace SICAFIN.Escritorio.Pantallas;

internal static class EtiquetaPrevencion
{
    internal static string DeCodigo(string codigo) => string.IsNullOrWhiteSpace(codigo)
        ? "No disponible"
        : Formatear(codigo);
    private static readonly TextInfo Texto = CultureInfo.GetCultureInfo("es-EC").TextInfo;

    private static string Formatear(string codigo) => string.Join(" ", codigo.Trim().Split('_').Select(palabra =>
        palabra.ToUpperInvariant() switch
        {
            "ROS" or "RESU" or "UAFE" or "PEP" or "NO" => palabra.ToUpperInvariant(),
            "REVISION" => "Revisión",
            _ => Texto.ToTitleCase(palabra.ToLowerInvariant()),
        }));
}

public sealed record OpcionPrevencion(string Codigo, string Etiqueta);
