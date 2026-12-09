namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Proveedor único de la fecha de negocio vigente según la zona horaria operativa de la caja
/// (<c>America/Guayaquil</c> por defecto, <c>ADR-036</c>), evitando que después de las 19:00 hora
/// local de Ecuador la fecha operativa salte al día siguiente por derivarse de UTC.
/// </summary>
public static class RelojNegocio
{
    /// <summary>Identificador IANA por defecto para Ecuador continental.</summary>
    public const string ZonaEcuadorContinental = "America/Guayaquil";

    private const string ZonaWindowsFallback = "SA Pacific Standard Time";

    private static readonly TimeZoneInfo ZonaPorDefecto = ResolverZona(ZonaEcuadorContinental);

    /// <summary>Obtiene la fecha de negocio actual en la zona horaria configurada (o Ecuador continental).</summary>
    public static DateOnly FechaActual(TimeProvider reloj, string? zonaHorariaId = null)
    {
        ArgumentNullException.ThrowIfNull(reloj);
        return FechaDesdeUtc(reloj.GetUtcNow(), zonaHorariaId);
    }

    /// <summary>Convierte un instante UTC a fecha de negocio en la zona horaria configurada.</summary>
    public static DateOnly FechaDesdeUtc(DateTimeOffset instanteUtc, string? zonaHorariaId = null)
    {
        var zona = string.IsNullOrWhiteSpace(zonaHorariaId)
            ? ZonaPorDefecto
            : ResolverZona(zonaHorariaId);
        var local = TimeZoneInfo.ConvertTime(instanteUtc, zona);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private static TimeZoneInfo ResolverZona(string zonaHorariaId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(zonaHorariaId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ZonaWindowsFallback);
        }
    }
}
