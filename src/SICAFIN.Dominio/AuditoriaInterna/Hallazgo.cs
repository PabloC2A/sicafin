using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.AuditoriaInterna;

/// <summary>
/// Hallazgo levantado durante una auditoría con criterio normativo y recomendación (<c>aud_hallazgo</c>, <c>SCRUM-119</c>).
/// Registro inmutable una vez persistido.
/// </summary>
public sealed class Hallazgo
{
    public const string RiesgoBajo = "BAJO";
    public const string RiesgoMedio = "MEDIO";
    public const string RiesgoAlto = "ALTO";

    public const string CodigoErrorDatos = "E-AUD-DATOS-HALLAZGO";

    private const int LongitudMaximaTextoLargo = 2000;
    private const int LongitudMaximaCriterio = 200;

    private static readonly HashSet<string> RiesgosPermitidos = new(StringComparer.Ordinal)
    {
        RiesgoBajo,
        RiesgoMedio,
        RiesgoAlto,
    };

    private Hallazgo(
        Guid hallazgoId,
        Guid auditoriaId,
        string titulo,
        string condicion,
        string criterio,
        Guid articuloId,
        string riesgo,
        string recomendacion)
    {
        HallazgoId = hallazgoId;
        AuditoriaId = auditoriaId;
        Titulo = titulo;
        Condicion = condicion;
        Criterio = criterio;
        ArticuloId = articuloId;
        Riesgo = riesgo;
        Recomendacion = recomendacion;
    }

    /// <summary>Identificador único UUID v7 del hallazgo.</summary>
    public Guid HallazgoId { get; }

    /// <summary>Identificador de la auditoría a la que pertenece.</summary>
    public Guid AuditoriaId { get; }

    /// <summary>Título resumido del hallazgo.</summary>
    public string Titulo { get; }

    /// <summary>Condición fáctica encontrada durante el examen.</summary>
    public string Condicion { get; }

    /// <summary>Criterio normativo o de control aplicado.</summary>
    public string Criterio { get; }

    /// <summary>Artículo de norma de respaldo (<c>reg_articulo_norma</c>).</summary>
    public Guid ArticuloId { get; }

    /// <summary>Nivel de riesgo calificado (<c>BAJO</c>, <c>MEDIO</c> o <c>ALTO</c>).</summary>
    public string Riesgo { get; }

    /// <summary>Recomendación correctiva emitida por el auditor.</summary>
    public string Recomendacion { get; }

    /// <summary>Crea un nuevo hallazgo de auditoría validando todas sus invariantes.</summary>
    public static Resultado<Hallazgo> Crear(
        Guid auditoriaId,
        string? titulo,
        string? condicion,
        string? criterio,
        Guid articuloId,
        string? riesgo,
        string? recomendacion,
        Guid? hallazgoId = null)
    {
        var id = hallazgoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del hallazgo es obligatorio.");
        }

        if (auditoriaId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La auditoría asociada al hallazgo es obligatoria.");
        }

        if (articuloId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El artículo normativo de criterio es obligatorio.");
        }

        var tituloNorm = ValidarTexto(titulo, "El título del hallazgo", LongitudMaximaTextoLargo);
        if (tituloNorm.EsFallo)
        {
            return tituloNorm.Error;
        }

        var condicionNorm = ValidarTexto(condicion, "La condición del hallazgo", LongitudMaximaTextoLargo);
        if (condicionNorm.EsFallo)
        {
            return condicionNorm.Error;
        }

        var criterioNorm = ValidarTexto(criterio, "El criterio normativo del hallazgo", LongitudMaximaCriterio);
        if (criterioNorm.EsFallo)
        {
            return criterioNorm.Error;
        }

        var recomendacionNorm = ValidarTexto(recomendacion, "La recomendación del hallazgo", LongitudMaximaTextoLargo);
        if (recomendacionNorm.EsFallo)
        {
            return recomendacionNorm.Error;
        }

        var riesgoNorm = string.IsNullOrWhiteSpace(riesgo) ? null : riesgo.Trim().ToUpperInvariant();
        if (riesgoNorm is null || !RiesgosPermitidos.Contains(riesgoNorm))
        {
            return Error.Funcional(CodigoErrorDatos, "El nivel de riesgo debe ser BAJO, MEDIO o ALTO.");
        }

        return new Hallazgo(
            id,
            auditoriaId,
            tituloNorm.Valor,
            condicionNorm.Valor,
            criterioNorm.Valor,
            articuloId,
            riesgoNorm,
            recomendacionNorm.Valor);
    }

    /// <summary>Reconstruye un hallazgo desde persistencia.</summary>
    public static Hallazgo Reconstruir(
        Guid hallazgoId,
        Guid auditoriaId,
        string titulo,
        string condicion,
        string criterio,
        Guid articuloId,
        string riesgo,
        string recomendacion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titulo);
        ArgumentException.ThrowIfNullOrWhiteSpace(condicion);
        ArgumentException.ThrowIfNullOrWhiteSpace(criterio);
        ArgumentException.ThrowIfNullOrWhiteSpace(riesgo);
        ArgumentException.ThrowIfNullOrWhiteSpace(recomendacion);

        return new Hallazgo(
            hallazgoId,
            auditoriaId,
            titulo.Trim(),
            condicion.Trim(),
            criterio.Trim(),
            articuloId,
            riesgo.Trim().ToUpperInvariant(),
            recomendacion.Trim());
    }

    /// <summary>
    /// Compromete una acción correctiva con responsable y fecha objetivo para atender este hallazgo
    /// (<c>Hallazgo.comprometerAccion</c>, <c>SCRUM-120 / CU-D14.2</c>).
    /// </summary>
    public Resultado<PlanAccion> ComprometerAccion(
        string? accion,
        Guid responsableId,
        DateOnly? fechaCompromiso = null,
        Guid? planAccionId = null) =>
        PlanAccion.Crear(HallazgoId, accion, responsableId, fechaCompromiso, planAccionId);

    private static Resultado<string> ValidarTexto(string? valor, string etiqueta, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return Error.Funcional(CodigoErrorDatos, $"{etiqueta} es obligatorio.");
        }

        var normalizado = valor.Trim();
        if (normalizado.Length > longitudMaxima)
        {
            return Error.Funcional(CodigoErrorDatos, $"{etiqueta} supera los {longitudMaxima} caracteres permitidos.");
        }

        return normalizado;
    }
}

/// <summary>
/// Evidencia documental asociada a un hallazgo de auditoría (<c>aud_evidencia</c>, <c>SCRUM-119</c>).
/// Registro inmutable una vez persistido.
/// </summary>
public sealed class EvidenciaAuditoria
{
    public const string CodigoErrorDatos = "E-AUD-DATOS-EVIDENCIA";

    private EvidenciaAuditoria(Guid evidenciaId, Guid hallazgoId, Guid? archivoId)
    {
        EvidenciaId = evidenciaId;
        HallazgoId = hallazgoId;
        ArchivoId = archivoId;
    }

    /// <summary>Identificador único UUID v7 de la evidencia.</summary>
    public Guid EvidenciaId { get; }

    /// <summary>Identificador del hallazgo respaldado.</summary>
    public Guid HallazgoId { get; }

    /// <summary>Archivo digital opcional archivado en <c>cmp_archivo_digital</c>.</summary>
    public Guid? ArchivoId { get; }

    /// <summary>Crea una evidencia vinculada a un hallazgo.</summary>
    public static Resultado<EvidenciaAuditoria> Crear(
        Guid hallazgoId,
        Guid? archivoId = null,
        Guid? evidenciaId = null)
    {
        var id = evidenciaId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la evidencia es obligatorio.");
        }

        if (hallazgoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El hallazgo asociado a la evidencia es obligatorio.");
        }

        if (archivoId.HasValue && archivoId.Value == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El archivo digital de la evidencia no puede ser un UUID vacío.");
        }

        return new EvidenciaAuditoria(id, hallazgoId, archivoId);
    }

    /// <summary>Reconstruye una evidencia desde persistencia.</summary>
    public static EvidenciaAuditoria Reconstruir(Guid evidenciaId, Guid hallazgoId, Guid? archivoId) =>
        new(evidenciaId, hallazgoId, archivoId);
}
