using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>Required text rule shared by the money laundering prevention catalogs.</summary>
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
