using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.AuditoriaInterna;

/// <summary>
/// Auditoría ejecutada por un auditor calificado sobre un período y plan de trabajo
/// (<c>aud_auditoria</c>, <c>SCRUM-119</c>, <c>SEPS-2025-0148</c>).
/// </summary>
public sealed class Auditoria
{
    public const string TipoExternaAnual = "EXTERNA_ANUAL";
    public const string TipoInterna = "INTERNA";
    public const string TipoArqueo = "ARQUEO";
    public const string TipoRevisionCartera = "REVISION_CARTERA";
    public const string TipoInspeccionSeps = "INSPECCION_SEPS";

    public const string OpinionSinSalvedades = "SIN_SALVEDADES";
    public const string OpinionConSalvedades = "CON_SALVEDADES";
    public const string OpinionAdversa = "ADVERSA";
    public const string OpinionAbstencion = "ABSTENCION";

    public const string CodigoErrorDatos = "E-AUD-DATOS-AUDITORIA";
    public const string CodigoErrorCerrada = "E-AUD-AUDITORIA-CERRADA";

    private static readonly HashSet<string> TiposPermitidos = new(StringComparer.Ordinal)
    {
        TipoExternaAnual,
        TipoInterna,
        TipoArqueo,
        TipoRevisionCartera,
        TipoInspeccionSeps,
    };

    private static readonly HashSet<string> OpinionesPermitidas = new(StringComparer.Ordinal)
    {
        OpinionSinSalvedades,
        OpinionConSalvedades,
        OpinionAdversa,
        OpinionAbstencion,
    };

    private Auditoria(
        Guid auditoriaId,
        Guid auditorId,
        Guid? planControlId,
        Guid? resolucionId,
        string tipo,
        DateOnly periodoDesde,
        DateOnly? periodoHasta,
        string? opinion,
        Guid? archivoInformeId)
    {
        AuditoriaId = auditoriaId;
        AuditorId = auditorId;
        PlanControlId = planControlId;
        ResolucionId = resolucionId;
        Tipo = tipo;
        PeriodoDesde = periodoDesde;
        PeriodoHasta = periodoHasta;
        Opinion = opinion;
        ArchivoInformeId = archivoInformeId;
    }

    /// <summary>Identificador único UUID v7 de la auditoría.</summary>
    public Guid AuditoriaId { get; }

    /// <summary>Auditor responsable (<c>aud_auditor</c>).</summary>
    public Guid AuditorId { get; }

    /// <summary>Plan de trabajo de control asociado, cuando aplica (<c>aud_plan_trabajo_control</c>).</summary>
    public Guid? PlanControlId { get; }

    /// <summary>Resolución de designación del órgano de gobierno, cuando aplica (<c>gob_resolucion_organo</c>).</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Tipo de auditoría ejecutada.</summary>
    public string Tipo { get; }

    /// <summary>Fecha inicial del período auditado.</summary>
    public DateOnly PeriodoDesde { get; }

    /// <summary>Fecha final del período auditado (opcional al abrir; obligatoria al emitir informe).</summary>
    public DateOnly? PeriodoHasta { get; }

    /// <summary>Opinión emitida al concluir la auditoría.</summary>
    public string? Opinion { get; }

    /// <summary>Archivo digital del informe de auditoría (<c>cmp_archivo_digital</c>).</summary>
    public Guid? ArchivoInformeId { get; }

    /// <summary>Indica si la auditoría ya cuenta con opinión formal emitida.</summary>
    public bool TieneInformeEmitido => !string.IsNullOrWhiteSpace(Opinion);

    /// <summary>Abre una nueva auditoría validando sus invariantes de apertura.</summary>
    public static Resultado<Auditoria> Crear(
        Guid auditorId,
        string? tipo,
        DateOnly periodoDesde,
        DateOnly? periodoHasta = null,
        Guid? planControlId = null,
        Guid? resolucionId = null,
        Guid? auditoriaId = null)
    {
        var id = auditoriaId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la auditoría es obligatorio.");
        }

        if (auditorId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El auditor responsable es obligatorio.");
        }

        var tipoNorm = string.IsNullOrWhiteSpace(tipo) ? null : tipo.Trim().ToUpperInvariant();
        if (tipoNorm is null || !TiposPermitidos.Contains(tipoNorm))
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El tipo de auditoría debe ser EXTERNA_ANUAL, INTERNA, ARQUEO, REVISION_CARTERA o INSPECCION_SEPS.");
        }

        if (periodoHasta.HasValue && periodoHasta.Value < periodoDesde)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La fecha final del período auditado no puede ser anterior a la fecha inicial.");
        }

        if (planControlId.HasValue && planControlId.Value == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El plan de trabajo vinculado no puede ser un UUID vacío.");
        }

        if (resolucionId.HasValue && resolucionId.Value == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La resolución vinculada no puede ser un UUID vacío.");
        }

        return new Auditoria(
            id,
            auditorId,
            planControlId,
            resolucionId,
            tipoNorm,
            periodoDesde,
            periodoHasta,
            opinion: null,
            archivoInformeId: null);
    }

    /// <summary>Reconstruye una auditoría desde persistencia.</summary>
    public static Auditoria Reconstruir(
        Guid auditoriaId,
        Guid auditorId,
        Guid? planControlId,
        Guid? resolucionId,
        string tipo,
        DateOnly periodoDesde,
        DateOnly? periodoHasta,
        string? opinion,
        Guid? archivoInformeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tipo);

        return new Auditoria(
            auditoriaId,
            auditorId,
            planControlId,
            resolucionId,
            tipo.Trim().ToUpperInvariant(),
            periodoDesde,
            periodoHasta,
            string.IsNullOrWhiteSpace(opinion) ? null : opinion.Trim().ToUpperInvariant(),
            archivoInformeId);
    }

    /// <summary>
    /// Registra un nuevo hallazgo sobre esta auditoría mientras no tenga informe emitido
    /// (<c>Auditoria.registrarHallazgo</c>, <c>SCRUM-119 CA-1</c>).
    /// </summary>
    public Resultado<Hallazgo> RegistrarHallazgo(
        string? titulo,
        string? condicion,
        string? criterio,
        Guid articuloId,
        string? riesgo,
        string? recomendacion,
        Guid? hallazgoId = null)
    {
        if (TieneInformeEmitido)
        {
            return Error.Funcional(
                CodigoErrorCerrada,
                "No se pueden registrar nuevos hallazgos en una auditoría que ya tiene informe emitido.");
        }

        return Hallazgo.Crear(
            AuditoriaId,
            titulo,
            condicion,
            criterio,
            articuloId,
            riesgo,
            recomendacion,
            hallazgoId);
    }

    /// <summary>
    /// Emite el informe final de la auditoría fijando la fecha de cierre del período, la opinión y el
    /// archivo digital de respaldo (<c>aud_auditoria</c>).
    /// </summary>
    public Resultado<Auditoria> EmitirInforme(
        DateOnly periodoHasta,
        string? opinion,
        Guid? archivoInformeId = null)
    {
        if (TieneInformeEmitido)
        {
            return Error.Funcional(
                CodigoErrorCerrada,
                "La auditoría ya cuenta con un informe emitido.");
        }

        if (periodoHasta < PeriodoDesde)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La fecha final del período auditado no puede ser anterior a la fecha inicial.");
        }

        var opinionNorm = string.IsNullOrWhiteSpace(opinion) ? null : opinion.Trim().ToUpperInvariant();
        if (opinionNorm is null || !OpinionesPermitidas.Contains(opinionNorm))
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La opinión de auditoría debe ser SIN_SALVEDADES, CON_SALVEDADES, ADVERSA o ABSTENCION.");
        }

        if (archivoInformeId.HasValue && archivoInformeId.Value == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El archivo del informe no puede ser un UUID vacío.");
        }

        return new Auditoria(
            AuditoriaId,
            AuditorId,
            PlanControlId,
            ResolucionId,
            Tipo,
            PeriodoDesde,
            periodoHasta,
            opinionNorm,
            archivoInformeId);
    }
}
