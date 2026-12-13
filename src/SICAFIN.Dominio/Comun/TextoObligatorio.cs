namespace SICAFIN.Dominio.Comun;

/// <summary>Validación común de campos de texto obligatorios con longitud máxima acotada.</summary>
internal static class TextoObligatorio
{
    /// <summary>Recorta extremos y comprueba la longitud del texto normalizado.</summary>
    public static Resultado<string> Validar(string? valor, int longitudMaxima, string codigo, string campo)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(longitudMaxima);
        ArgumentException.ThrowIfNullOrWhiteSpace(campo);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        var limpio = valor?.Trim() ?? string.Empty;
        return limpio.Length == 0 || limpio.Length > longitudMaxima
            ? Error.Funcional(codigo, $"Ingrese {campo} (hasta {longitudMaxima} caracteres).")
            : limpio;
    }
}
