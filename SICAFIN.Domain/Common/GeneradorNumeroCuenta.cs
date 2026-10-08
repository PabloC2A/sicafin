namespace SICAFIN.Domain.Common;

/// <summary>
/// Formateador puro de números de cuenta. Prefijos: AHO (ahorros),
/// CRE (créditos), APO (aportes). Formato: {prefijo}-{sucursal:2}-{secuencial:6D}.
/// Ejemplo: AHO-01-000123
/// </summary>
public static class GeneradorNumeroCuenta
{
    private static readonly string[] PrefijosValidos = ["AHO", "CRE", "APO"];

    public static string Generar(string prefijo, string codigoSucursal, int secuencial)
    {
        if (string.IsNullOrWhiteSpace(prefijo) || !PrefijosValidos.Contains(prefijo.Trim().ToUpperInvariant()))
            throw new DomainException($"Prefijo '{prefijo}' no válido (AHO, CRE, APO).");
        if (string.IsNullOrWhiteSpace(codigoSucursal))
            throw new DomainException("El código de sucursal es obligatorio.");
        var codigo = codigoSucursal.Trim();
        var normalizado = codigo.PadLeft(2, '0');
        if (codigo.Length > 2 || !codigo.All(char.IsAsciiDigit) || normalizado == "00")
            throw new DomainException("El código de sucursal debe ser 01-99.");
        if (secuencial <= 0 || secuencial > 999999)
            throw new DomainException("El secuencial debe estar entre 1 y 999999.");

        return $"{prefijo.Trim().ToUpperInvariant()}-{normalizado}-{secuencial:D6}";
    }

    public static bool EsValido(string numero, string prefijo)
    {
        if (string.IsNullOrWhiteSpace(numero) || string.IsNullOrWhiteSpace(prefijo))
            return false;

        var partes = numero.Trim().Split('-');
        return partes.Length == 3 &&
               partes[0].Equals(prefijo.Trim(), StringComparison.OrdinalIgnoreCase) &&
               partes[1].Length == 2 &&
               partes[1].All(char.IsAsciiDigit) &&
               partes[1] != "00" &&
               partes[2].Length == 6 &&
               partes[2].All(char.IsAsciiDigit) &&
               partes[2] != "000000";
    }
}
