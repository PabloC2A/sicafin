using System.Collections.Frozen;

namespace SICAFIN.Escritorio.Pantallas;

internal static class EtiquetaPrevencion
{
    private static readonly FrozenDictionary<string, string> Etiquetas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["NO"] = "NO",
        ["REVISION"] = "Revisión",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    internal static string DeCodigo(string codigo) => string.IsNullOrWhiteSpace(codigo)
        ? "No disponible"
        : string.Join(' ', codigo.Split(['_', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(palabra => Etiquetas.TryGetValue(palabra, out var etiqueta)
                ? etiqueta
                : FormatosOperativos.HumanizarCodigo(palabra)));
}

public sealed record OpcionPrevencion(string Codigo, string Etiqueta);
