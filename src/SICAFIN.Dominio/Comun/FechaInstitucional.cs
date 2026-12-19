namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Conversión determinística de instantes UTC a la fecha calendario institucional de Ecuador
/// (<c>America/Guayaquil</c>, UTC-5 permanente sin horario de verano) para evaluación de plazos
/// legales, regulatorios y reportes sin depender de la zona horaria del sistema operativo.
/// </summary>
public static class FechaInstitucional
{
    /// <summary>Desfase permanente de Ecuador continental respecto a UTC (-05:00).</summary>
    public static readonly TimeSpan DesfaseEcuador = TimeSpan.FromHours(-5);

    /// <summary>Convierte un instante UTC a la fecha calendario oficial en Ecuador (UTC-5).</summary>
    public static DateOnly DesdeUtc(DateTimeOffset instanteUtc) =>
        DateOnly.FromDateTime(instanteUtc.ToOffset(DesfaseEcuador).DateTime);
}
