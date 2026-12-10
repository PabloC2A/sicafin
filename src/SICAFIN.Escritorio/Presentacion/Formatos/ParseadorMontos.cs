using System.Globalization;

namespace SICAFIN.Escritorio.Presentacion.Formatos;

/// <summary>Convierte entradas textuales de montos y tasas a enteros exactos sin redondeo.</summary>
internal static class ParseadorMontos
{
    public static bool IntentarConvertirExacto(
        string? entrada,
        int factor,
        out long resultado,
        long maximoUnidades = long.MaxValue,
        int longitudMaxima = 24,
        int? maximoDecimales = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(factor);
        resultado = 0;
        var texto = entrada?.Trim().Replace(',', '.');
        if (texto is not { Length: > 0 } || texto.Length > longitudMaxima)
        {
            return false;
        }

        if (maximoDecimales is { } limiteDecimales
            && texto.IndexOf('.') is >= 0 and var punto
            && texto.Length - punto - 1 > limiteDecimales)
        {
            return false;
        }

        if (!decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            || valor > (decimal)maximoUnidades / factor)
        {
            return false;
        }

        var unidades = valor * factor;
        if (unidades != decimal.Truncate(unidades))
        {
            return false;
        }

        resultado = (long)unidades;
        return true;
    }

    public static bool IntentarConvertirDolaresACentavos(
        string? entrada,
        out long centavos,
        long maximoCentavos = long.MaxValue,
        int longitudMaxima = 24,
        int? maximoDecimales = null) =>
        IntentarConvertirExacto(entrada, 100, out centavos, maximoCentavos, longitudMaxima, maximoDecimales);

    /// <summary>Formatea una tasa en millonésimas como porcentaje legible.</summary>
    public static string FormatearPorcentaje(long millonesimas) =>
        $"{(millonesimas / 10_000m).ToString("0.00", CultureInfo.InvariantCulture)} %";
}
