using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Estado de una alerta de cumplimiento normativo (<c>reg_alerta_cumplimiento.estado</c>, <c>ES-19</c>).</summary>
public enum EstadoAlertaCumplimiento
{
    Abierta = 1,
    EnGestion = 2,
    Cerrada = 3,
}

/// <summary>
/// Alerta de cumplimiento normativo generada por evaluación de reglas y atendida por decisión
/// humana del representante legal (<c>reg_alerta_cumplimiento</c>; <c>ES-19</c>, <c>DEC-43</c>, <c>SCRUM-145</c>).
/// </summary>
public sealed class AlertaCumplimiento
{
    public const string EstadoAbierta = "ABIERTA";
    public const string EstadoEnGestion = "EN_GESTION";
    public const string EstadoCerrada = "CERRADA";

    public const int LongitudMaximaJustificacion = 2000;

    public const string CodigoErrorDatos = "E-REG-ALERTA-DATOS";
    public const string CodigoErrorEstado = "E-REG-ALERTA-ESTADO";
    public const string CodigoErrorDecisionHumana = "E-REG-ALERTA-DECISION-HUMANA";
    public const string CodigoErrorJustificacion = "E-REG-ALERTA-JUSTIFICACION";

    private AlertaCumplimiento(
        Guid alertaCumplimientoId,
        Guid evaluacionId,
        DateTimeOffset fechaUtc,
        EstadoAlertaCumplimiento estado,
        Guid responsableId,
        string? justificacion,
        Guid? evidenciaArchivoId)
    {
        AlertaCumplimientoId = alertaCumplimientoId;
        EvaluacionId = evaluacionId;
        FechaUtc = fechaUtc.ToUniversalTime();
        Estado = estado;
        ResponsableId = responsableId;
        Justificacion = justificacion;
        EvidenciaArchivoId = evidenciaArchivoId;
    }

    public Guid AlertaCumplimientoId { get; }
    public Guid EvaluacionId { get; }
    public DateTimeOffset FechaUtc { get; }
    public EstadoAlertaCumplimiento Estado { get; }
    public Guid ResponsableId { get; }
    public string? Justificacion { get; }
    public Guid? EvidenciaArchivoId { get; }

    /// <summary>Crea una alerta de cumplimiento en estado inicial <c>ABIERTA</c>.</summary>
    public static Resultado<AlertaCumplimiento> CrearAbierta(
        Guid alertaCumplimientoId,
        Guid evaluacionId,
        DateTimeOffset fechaUtc,
        Guid responsableId,
        string? justificacionInicial = null)
    {
        if (alertaCumplimientoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la alerta de cumplimiento es obligatorio.");
        }

        if (evaluacionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La evaluación de cumplimiento asociada es obligatoria.");
        }

        if (fechaUtc == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha UTC de la alerta es obligatoria.");
        }

        if (responsableId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El responsable asignado a la alerta es obligatorio.");
        }

        var justificacionRes = NormalizarJustificacionOpcional(justificacionInicial);
        if (justificacionRes.EsFallo)
        {
            return justificacionRes.Error;
        }

        return new AlertaCumplimiento(
            alertaCumplimientoId,
            evaluacionId,
            fechaUtc,
            EstadoAlertaCumplimiento.Abierta,
            responsableId,
            justificacionRes.Valor,
            null);
    }

    /// <summary>Rehidrata una alerta persistida desde <c>reg_alerta_cumplimiento</c>.</summary>
    public static AlertaCumplimiento Rehidratar(
        Guid alertaCumplimientoId,
        Guid evaluacionId,
        DateTimeOffset fechaUtc,
        EstadoAlertaCumplimiento estado,
        Guid responsableId,
        string? justificacion,
        Guid? evidenciaArchivoId = null) =>
        new(
            alertaCumplimientoId,
            evaluacionId,
            fechaUtc,
            estado,
            responsableId,
            justificacion,
            evidenciaArchivoId);

    /// <summary>
    /// Asigna responsable y registra la acción correctiva o descargo poniendo la alerta en
    /// <c>EN_GESTION</c> (<c>AlertaCumplimiento.gestionar</c>, <c>ES-19</c>, <c>DEC-43</c>).
    /// </summary>
    public Resultado<AlertaCumplimiento> Gestionar(
        Guid responsableId,
        string? accionODescargo,
        bool esActorHumano = true,
        Guid? evidenciaArchivoId = null)
    {
        if (!esActorHumano)
        {
            return Error.Funcional(
                CodigoErrorDecisionHumana,
                "La atención y gestión de alertas de cumplimiento requiere decisión de un actor humano.");
        }

        if (Estado == EstadoAlertaCumplimiento.Cerrada)
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "La alerta de cumplimiento ya se encuentra cerrada y no admite nueva gestión.");
        }

        if (responsableId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Debe asignar un usuario responsable válido para gestionar la alerta.");
        }

        if (evidenciaArchivoId is { } archivo && archivo == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El identificador del archivo de evidencia no puede ser vacío.");
        }

        var accionRes = ValidarJustificacionObligatoria(
            accionODescargo,
            "La acción correctiva o descargo es obligatoria para gestionar la alerta.");
        if (accionRes.EsFallo)
        {
            return accionRes.Error;
        }

        return new AlertaCumplimiento(
            AlertaCumplimientoId,
            EvaluacionId,
            FechaUtc,
            EstadoAlertaCumplimiento.EnGestion,
            responsableId,
            accionRes.Valor,
            evidenciaArchivoId ?? EvidenciaArchivoId);
    }

    /// <summary>
    /// Cierra la alerta con justificación cuando el incumplimiento fue subsanado; si persiste en
    /// la evaluación vigente, mantiene la alerta en <c>EN_GESTION</c> (<c>AlertaCumplimiento.cerrar</c>,
    /// <c>CA-2</c>, <c>DEC-43</c>).
    /// </summary>
    public Resultado<AlertaCumplimiento> Cerrar(
        string? justificacionCierre,
        bool incumplimientoPersiste,
        bool esActorHumano = true,
        Guid? evidenciaArchivoId = null)
    {
        if (!esActorHumano)
        {
            return Error.Funcional(
                CodigoErrorDecisionHumana,
                "El cierre de alertas de cumplimiento requiere decisión de un actor humano.");
        }

        if (Estado != EstadoAlertaCumplimiento.EnGestion)
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "Solo se puede intentar el cierre de una alerta que se encuentre en estado EN_GESTION.");
        }

        if (evidenciaArchivoId is { } archivo && archivo == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El identificador del archivo de evidencia no puede ser vacío.");
        }

        var justificacionRes = ValidarJustificacionObligatoria(
            justificacionCierre,
            "La justificación de cierre es obligatoria para documentar la resolución de la alerta.");
        if (justificacionRes.EsFallo)
        {
            return justificacionRes.Error;
        }

        var evidenciaFinal = evidenciaArchivoId ?? EvidenciaArchivoId;
        if (incumplimientoPersiste)
        {
            return new AlertaCumplimiento(
                AlertaCumplimientoId,
                EvaluacionId,
                FechaUtc,
                EstadoAlertaCumplimiento.EnGestion,
                ResponsableId,
                justificacionRes.Valor,
                evidenciaFinal);
        }

        return new AlertaCumplimiento(
            AlertaCumplimientoId,
            EvaluacionId,
            FechaUtc,
            EstadoAlertaCumplimiento.Cerrada,
            ResponsableId,
            justificacionRes.Valor,
            evidenciaFinal);
    }

    public string EstadoComoTexto() => Estado switch
    {
        EstadoAlertaCumplimiento.Abierta => EstadoAbierta,
        EstadoAlertaCumplimiento.EnGestion => EstadoEnGestion,
        EstadoAlertaCumplimiento.Cerrada => EstadoCerrada,
        _ => throw new ArgumentOutOfRangeException(nameof(Estado), Estado, "Estado de alerta de cumplimiento no reconocido."),
    };

    public static Resultado<EstadoAlertaCumplimiento> ParsearEstado(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            EstadoAbierta => EstadoAlertaCumplimiento.Abierta,
            EstadoEnGestion => EstadoAlertaCumplimiento.EnGestion,
            EstadoCerrada => EstadoAlertaCumplimiento.Cerrada,
            _ => Error.Funcional(
                CodigoErrorEstado,
                "El estado de la alerta debe ser ABIERTA, EN_GESTION o CERRADA."),
        };

    private static Resultado<string?> NormalizarJustificacionOpcional(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Resultado<string?>.Exito(null);
        }

        var limpio = texto.Trim();
        if (limpio.Length > LongitudMaximaJustificacion)
        {
            return Error.Funcional(
                CodigoErrorJustificacion,
                "La justificación o descargo de la alerta no puede superar 2000 caracteres.");
        }

        return Resultado<string?>.Exito(limpio);
    }

    private static Resultado<string> ValidarJustificacionObligatoria(string? texto, string mensajeVacio)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            return Error.Funcional(CodigoErrorJustificacion, mensajeVacio);
        }

        if (limpio.Length > LongitudMaximaJustificacion)
        {
            return Error.Funcional(
                CodigoErrorJustificacion,
                "La justificación o descargo de la alerta no puede superar 2000 caracteres.");
        }

        return limpio;
    }
}
