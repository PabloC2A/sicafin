namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>Normalización de campos opcionales al componer los comandos de los formularios.</summary>
internal static class TextoSocioUi
{
    public static string? Opcional(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
