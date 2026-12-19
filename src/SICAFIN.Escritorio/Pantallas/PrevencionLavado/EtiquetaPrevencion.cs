using System.Globalization;

namespace SICAFIN.Escritorio.Pantallas;

internal static class EtiquetaPrevencion
{
    internal static string DeCodigo(string codigo) => string.IsNullOrWhiteSpace(codigo)
        ? "No disponible"
        : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(codigo.Trim().Replace('_', ' ').ToLowerInvariant());
}

public sealed record OpcionPrevencion(string Codigo, string Etiqueta);
