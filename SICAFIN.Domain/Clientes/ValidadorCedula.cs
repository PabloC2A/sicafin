using System.Globalization;

namespace SICAFIN.Domain.Clientes;

public static class ValidadorCedula
{
    public static bool EsValida(string cedula)
    {
        if (string.IsNullOrWhiteSpace(cedula) || cedula.Length != 10)
            return false;

        if (!cedula.All(char.IsAsciiDigit))
            return false;

        var provincia = int.Parse(cedula[..2], CultureInfo.InvariantCulture);
        if (!EsProvincia(provincia))
            return false;

        var digitos = cedula.Select(c => c - '0').ToArray();
        var coeficientes = new[] { 2, 1, 2, 1, 2, 1, 2, 1, 2 };
        var suma = 0;

        for (var i = 0; i < 9; i++)
        {
            var producto = digitos[i] * coeficientes[i];
            if (producto > 9)
                producto -= 9;
            suma += producto;
        }

        var digitoVerificador = (10 - (suma % 10)) % 10;
        return digitoVerificador == digitos[9];
    }

    /// <summary>
    /// RUC de 13 dígitos (SRI): tercer dígito 0-5 persona natural (cédula +
    /// 001), 6 entidad pública (módulo 11 + 0001) y 9 sociedad privada
    /// (módulo 11 + 001). La caja afilia naturales y jurídicas.
    /// </summary>
    public static bool EsRucValido(string ruc)
    {
        if (string.IsNullOrWhiteSpace(ruc) || ruc.Length != 13)
            return false;

        if (!ruc.All(char.IsAsciiDigit))
            return false;

        if (!EsProvincia(int.Parse(ruc[..2], CultureInfo.InvariantCulture)))
            return false;

        return (ruc[2] - '0') switch
        {
            <= 5 => EsRucNatural(ruc),
            6 => EsRucPublico(ruc),
            9 => EsRucPrivado(ruc),
            _ => false
        };
    }

    private static bool EsProvincia(int provincia) =>
        (provincia >= 1 && provincia <= 24) || provincia == 30;

    private static bool EsRucNatural(string ruc) =>
        ruc.EndsWith("001", StringComparison.Ordinal) && EsValida(ruc[..10]);

    private static bool EsRucPrivado(string ruc)
    {
        if (!ruc.EndsWith("001", StringComparison.Ordinal))
            return false;

        ReadOnlySpan<int> coeficientes = [4, 3, 2, 7, 6, 5, 4, 3, 2];
        var suma = 0;
        for (var i = 0; i < 9; i++)
            suma += (ruc[i] - '0') * coeficientes[i];

        var digito = 11 - (suma % 11);
        if (digito == 11)
            digito = 0;
        if (digito == 10)
            return false;

        return digito == ruc[9] - '0';
    }

    private static bool EsRucPublico(string ruc)
    {
        if (!ruc.EndsWith("0001", StringComparison.Ordinal))
            return false;

        ReadOnlySpan<int> coeficientes = [3, 2, 7, 6, 5, 4, 3, 2];
        var suma = 0;
        for (var i = 0; i < 8; i++)
            suma += (ruc[i] - '0') * coeficientes[i];

        var digito = 11 - (suma % 11);
        if (digito == 11)
            digito = 0;
        if (digito == 10)
            return false;

        return digito == ruc[8] - '0';
    }
}
