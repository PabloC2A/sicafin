using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>
/// Verificación independiente anual del sistema de prevención de lavado de activos vinculada a una
/// auditoría (<c>aud_verificacion_independiente_pla</c>, <c>SCRUM-119 CA-3</c>).
/// Registro inmutable una vez persistido.
/// </summary>
public sealed class VerificacionIndependientePla
{
    public const string CodigoErrorDatos = "E-AUD-DATOS-VERIFICACION-PLA";

    private const int AnioMinimo = 2000;
    private const int AnioMaximo = 2100;
    private const int LongitudMaximaConclusion = 2000;

    private VerificacionIndependientePla(
        Guid verificacionPlaId,
        Guid auditoriaId,
        int anio,
        string conclusion)
    {
        VerificacionPlaId = verificacionPlaId;
        AuditoriaId = auditoriaId;
        Anio = anio;
        Conclusion = conclusion;
    }

    /// <summary>Identificador único UUID v7 de la verificación independiente PLA.</summary>
    public Guid VerificacionPlaId { get; }

    /// <summary>Auditoría que soporta la verificación independiente PLA.</summary>
    public Guid AuditoriaId { get; }

    /// <summary>Año evaluado del sistema de prevención de lavado de activos.</summary>
    public int Anio { get; }

    /// <summary>Conclusión formal de la verificación independiente.</summary>
    public string Conclusion { get; }

    /// <summary>Crea una nueva verificación independiente PLA validando sus invariantes.</summary>
    public static Resultado<VerificacionIndependientePla> Crear(
        Guid auditoriaId,
        int anio,
        string? conclusion,
        Guid? verificacionPlaId = null)
    {
        var id = verificacionPlaId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la verificación PLA es obligatorio.");
        }

        if (auditoriaId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La auditoría asociada a la verificación PLA es obligatoria.");
        }

        if (anio is < AnioMinimo or > AnioMaximo)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El año de la verificación independiente PLA debe encontrarse entre 2000 y 2100.");
        }

        if (string.IsNullOrWhiteSpace(conclusion))
        {
            return Error.Funcional(CodigoErrorDatos, "La conclusión de la verificación independiente PLA es obligatoria.");
        }

        var conclusionNorm = conclusion.Trim();
        if (conclusionNorm.Length > LongitudMaximaConclusion)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La conclusión de la verificación independiente PLA supera los 2000 caracteres permitidos.");
        }

        return new VerificacionIndependientePla(id, auditoriaId, anio, conclusionNorm);
    }

    /// <summary>Reconstruye una verificación independiente PLA desde persistencia.</summary>
    public static VerificacionIndependientePla Reconstruir(
        Guid verificacionPlaId,
        Guid auditoriaId,
        int anio,
        string conclusion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(conclusion);
        return new VerificacionIndependientePla(verificacionPlaId, auditoriaId, anio, conclusion.Trim());
    }
}
