using System.Collections.Frozen;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Presenta referencias cuando el contrato no entrega un número comercial.</summary>
internal static class ReferenciaAuditoria
{
    private static readonly FrozenDictionary<string, string> Etiquetas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["CRITICO"] = "Crítico",
        ["EN_CURSO"] = "En curso",
        ["INTEGRIDAD_VALIDADA"] = "Integridad validada",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    internal static string Corta(string? id) => FormatosOperativos.FormatearReferencia(id);

    internal static string Etiqueta(string? valor) => string.IsNullOrWhiteSpace(valor)
        ? "Sin informar"
        : Etiquetas.TryGetValue(valor, out var etiqueta) ? etiqueta : FormatosOperativos.HumanizarCodigo(valor);
}
