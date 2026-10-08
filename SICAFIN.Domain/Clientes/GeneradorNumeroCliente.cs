namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Formateador puro de números de cliente. No genera secuencias ni accede a
/// reloj o base de datos: el secuencial lo provee la persistencia
/// (<see cref="ISecuenciaNumeroCliente"/>) para garantizar unicidad.
/// Formato: CLI-{codigoSucursal:2}-{secuencial:6D}.
/// Ejemplo: CLI-01-000001
/// </summary>
public static class GeneradorNumeroCliente
{
    /// <summary>
    /// Construye un número de cliente a partir del código de sucursal y el
    /// secuencial persistido. El código de sucursal debe ser de 2 dígitos
    /// (coherente con el campo AREA del sistema legacy).
    /// </summary>
    public static string Generar(string codigoSucursal, int secuencial)
    {
        if (string.IsNullOrWhiteSpace(codigoSucursal))
            throw new Common.DomainException("El código de sucursal es obligatorio para numerar al cliente.");

        if (secuencial <= 0 || secuencial > 999999)
            throw new Common.DomainException("El secuencial debe estar entre 1 y 999999.");

        var codigo = codigoSucursal.Trim();
        var normalizado = codigo.PadLeft(2, '0');
        if (codigo.Length > 2 || !codigo.All(char.IsAsciiDigit) || normalizado == "00")
            throw new Common.DomainException("El código de sucursal debe ser 01-99.");

        return $"CLI-{normalizado}-{secuencial:D6}";
    }

    /// <summary>
    /// Valida el formato de un número de cliente.
    /// </summary>
    public static bool EsValido(string numeroCliente)
    {
        if (string.IsNullOrWhiteSpace(numeroCliente))
            return false;

        var partes = numeroCliente.Trim().Split('-');
        return partes.Length == 3 &&
               partes[0] == "CLI" &&
               partes[1].Length == 2 &&
               partes[1].All(char.IsAsciiDigit) &&
               partes[1] != "00" &&
               partes[2].Length == 6 &&
               partes[2].All(char.IsAsciiDigit) &&
               partes[2] != "000000";
    }
}
