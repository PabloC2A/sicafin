namespace SICAFIN.Dominio.Comun;

/// <summary>Validación común de campos de texto obligatorios con longitud máxima acotada.</summary>
internal static class TextoObligatorio
{
    public static Resultado<string> Validar(string? valor, int longitudMaxima, string codigo, string campo)
    {
        var limpio = valor?.Trim() ?? string.Empty;
        return limpio.Length == 0 || limpio.Length > longitudMaxima
            ? Error.Funcional(codigo, $"Ingrese {campo} (hasta {longitudMaxima} caracteres).")
            : limpio;
    }
}
