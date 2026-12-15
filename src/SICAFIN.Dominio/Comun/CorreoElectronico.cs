namespace SICAFIN.Dominio.Comun;

/// <summary>Valida una dirección de contacto simple, admitiendo espacios solo en los extremos.</summary>
public static class CorreoElectronico
{
    public static bool EsValido(string? correo)
    {
        var texto = correo?.Trim();
        if (texto is not { Length: > 0 and <= 254 } || texto.Any(static c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return false;
        }

        var arroba = texto.IndexOf('@');
        if (arroba is <= 0 or > 64 || arroba != texto.LastIndexOf('@')
            || texto[0] == '.' || texto[arroba - 1] == '.' || texto.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        var dominio = texto[(arroba + 1)..];
        return dominio.Contains('.', StringComparison.Ordinal)
            && dominio.Split('.').All(static etiqueta => etiqueta.Length is > 0 and <= 63
                && etiqueta[0] != '-' && etiqueta[^1] != '-'
                && etiqueta.All(static c => char.IsLetterOrDigit(c) || c == '-'));
    }
}
