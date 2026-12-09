using System.Globalization;

namespace SICAFIN.Escritorio.Presentacion;

/// <summary>Presenta fechas civiles sin cambiar los valores de contrato ni la zona de los instantes.</summary>
internal static class FechaVisible
{
    private const string FormatoFecha = "dd/MM/yyyy";

    public static string Formatear(object? valor) => valor switch
    {
        DateOnly fecha => fecha.ToString(FormatoFecha, CultureInfo.InvariantCulture),
        DateTime fecha => fecha.ToString(FormatoFecha + " HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset fecha => fecha.ToString(FormatoFecha + " HH:mm:ss zzz", CultureInfo.InvariantCulture),
        string texto => DesdeTexto(texto),
        _ => valor?.ToString() ?? string.Empty,
    };

    public static string AFechaIso(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        return DateOnly.TryParseExact(texto.Trim(), FormatoFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : texto;
    }

    public static string AInstanteIso(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var limpio = texto.Trim();
        if (limpio.Length <= 11 || limpio[10] is not (' ' or 'T'))
        {
            return texto;
        }

        var dia = limpio[..10];
        var iso = AFechaIso(dia);
        return iso == dia ? texto : iso + "T" + limpio[11..];
    }

    private static string DesdeTexto(string texto)
    {
        if (texto.Length < 10
            || !DateOnly.TryParseExact(texto.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return texto;
        }

        var dia = fecha.ToString(FormatoFecha, CultureInfo.InvariantCulture);
        return texto.Length switch
        {
            10 => dia,
            >= 16 when texto[10] is 'T' or ' ' && texto[13] == ':' => dia + " " + texto[11..],
            _ => texto,
        };
    }
}
