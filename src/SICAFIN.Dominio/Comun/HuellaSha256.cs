namespace SICAFIN.Dominio.Comun;

/// <summary>Formato hexadecimal de una huella SHA-256 de 32 bytes.</summary>
public static class HuellaSha256
{
    public static bool EsValida(string? valor) => valor is { Length: 64 } && valor.All(char.IsAsciiHexDigit);

    public static bool EsMinuscula(string? valor) =>
        valor is not null && EsValida(valor) && !valor.Any(char.IsAsciiLetterUpper);
}
