using System.Globalization;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Presenta referencias cuando el contrato no entrega un número comercial.</summary>
internal static class ReferenciaAuditoria
{
    internal static string Corta(string? id) => string.IsNullOrWhiteSpace(id)
        ? "Sin referencia"
        : $"Ref. {id[..Math.Min(8, id.Length)]}";

    internal static string Etiqueta(string? valor) => string.IsNullOrWhiteSpace(valor)
        ? "Sin informar"
        : valor.ToUpperInvariant() switch
        {
            "CRITICO" => "Crítico",
            "EN_CURSO" => "En curso",
            _ => CultureInfo.GetCultureInfo("es-EC").TextInfo.ToTitleCase(valor.Replace('_', ' ').ToLowerInvariant()),
        };
}
