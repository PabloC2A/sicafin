using System;
using System.Globalization;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Formatos de fecha de presentación compartidos por el cromo y la portada.
/// </summary>
public static class FormatoFecha
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>"23 de Septiembre, 2026": fecha larga con el mes en mayúscula inicial.</summary>
    public static string Larga(DateOnly fecha)
    {
        var mes = fecha.ToString("MMMM", Cultura);
        var mesTitulo = char.ToUpper(mes[0], Cultura) + mes[1..];
        return $"{fecha.Day:00} de {mesTitulo}, {fecha.Year}";
    }
}
