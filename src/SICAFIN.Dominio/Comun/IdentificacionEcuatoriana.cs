namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Validaciones de identificación ecuatoriana (RUC SRI de 13 dígitos) y formato de correo
/// electrónico compartidas en el núcleo del dominio sin acoplar identidad con institución.
/// </summary>
public static class IdentificacionEcuatoriana
{
    private static readonly int[] CoeficientesNatural = [2, 1, 2, 1, 2, 1, 2, 1, 2];
    private static readonly int[] CoeficientesPrivada = [4, 3, 2, 7, 6, 5, 4, 3, 2];
    private static readonly int[] CoeficientesPublica = [3, 2, 7, 6, 5, 4, 3, 2];

    /// <summary>Valida el algoritmo oficial SRI del RUC ecuatoriano de 13 dígitos (natural, privada o pública).</summary>
    public static bool EsRucValido(string? ruc)
    {
        if (string.IsNullOrWhiteSpace(ruc))
        {
            return false;
        }

        var texto = ruc.Trim();
        if (texto.Length != 13 || !texto.All(char.IsAsciiDigit))
        {
            return false;
        }

        var provincia = (texto[0] - '0') * 10 + (texto[1] - '0');
        if ((provincia < 1 || provincia > 24) && provincia != 30)
        {
            return false;
        }

        var tercerDigito = texto[2] - '0';
        return tercerDigito switch
        {
            <= 5 => EstablecimientoValido(texto, inicio: 10) && ValidarModulo10(texto),
            9 => EstablecimientoValido(texto, inicio: 10) && ValidarModulo11(texto, CoeficientesPrivada, indiceVerificador: 9),
            6 => EstablecimientoValido(texto, inicio: 9) && ValidarModulo11(texto, CoeficientesPublica, indiceVerificador: 8),
            _ => false,
        };
    }

    /// <summary>Valida la sintaxis básica de un correo electrónico institucional o personal.</summary>
    public static bool EsCorreoValido(string? correo)
    {
        if (string.IsNullOrEmpty(correo) || correo.Length > 254 || correo.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var arroba = correo.IndexOf('@');
        if (arroba <= 0 || arroba != correo.LastIndexOf('@') || arroba >= correo.Length - 1)
        {
            return false;
        }

        var dominio = correo[(arroba + 1)..];
        var punto = dominio.IndexOf('.');
        return punto > 0 && punto < dominio.Length - 1;
    }

    private static bool EstablecimientoValido(string ruc, int inicio)
    {
        var numero = 0;
        for (var i = inicio; i < 13; i++)
        {
            numero = numero * 10 + (ruc[i] - '0');
        }

        return numero >= 1;
    }

    private static bool ValidarModulo10(string ruc)
    {
        var suma = 0;
        for (var i = 0; i < 9; i++)
        {
            var producto = (ruc[i] - '0') * CoeficientesNatural[i];
            if (producto >= 10)
            {
                producto -= 9;
            }

            suma += producto;
        }

        var residuo = suma % 10;
        var esperado = residuo == 0 ? 0 : 10 - residuo;
        return esperado == (ruc[9] - '0');
    }

    private static bool ValidarModulo11(string ruc, int[] coeficientes, int indiceVerificador)
    {
        var suma = 0;
        for (var i = 0; i < coeficientes.Length; i++)
        {
            suma += (ruc[i] - '0') * coeficientes[i];
        }

        var residuo = suma % 11;
        var esperado = residuo == 0 ? 0 : 11 - residuo;
        if (esperado == 10)
        {
            return false;
        }

        return esperado == (ruc[indiceVerificador] - '0');
    }
}
