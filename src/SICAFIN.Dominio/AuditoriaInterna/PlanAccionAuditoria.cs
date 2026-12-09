using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.AuditoriaInterna;

/// <summary>
/// Resultado de registrar un seguimiento sobre un plan de acción: plan con estado actualizado
/// y el registro inmutable de seguimiento (<c>SCRUM-120 / CU-D14.2</c>).
/// </summary>
public sealed record ResultadoSeguimientoPlan(
    PlanAccion PlanActualizado,
    SeguimientoPlanAccion Seguimiento);

/// <summary>
/// Plan de acción comprometido para subsanar un hallazgo de auditoría (<c>aud_plan_accion</c>, <c>ES-18</c>, <c>SCRUM-120</c>).
/// </summary>
public sealed class PlanAccion
{
    public const string EstadoPendiente = "PENDIENTE";
    public const string EstadoEnCurso = "EN_CURSO";
    public const string EstadoCumplido = "CUMPLIDO";

    public const string CodigoErrorDatos = "E-AUD-DATOS-PLAN-ACCION";
    public const string CodigoErrorTransicion = "E-AUD-ESTADO-PLAN-ACCION";
    public const string CodigoErrorIndependencia = Auditor.CodigoErrorIndependencia;

    private const int LongitudMaximaAccion = 2000;

    private static readonly HashSet<string> EstadosPermitidos = new(StringComparer.Ordinal)
    {
        EstadoPendiente,
        EstadoEnCurso,
        EstadoCumplido,
    };

    private PlanAccion(
        Guid planAccionId,
        Guid hallazgoId,
        string accion,
        Guid responsableId,
        DateOnly? fechaCompromiso,
        string estado)
    {
        PlanAccionId = planAccionId;
        HallazgoId = hallazgoId;
        Accion = accion;
        ResponsableId = responsableId;
        FechaCompromiso = fechaCompromiso;
        Estado = estado;
    }

    /// <summary>Identificador único UUID v7 del plan de acción.</summary>
    public Guid PlanAccionId { get; }

    /// <summary>Identificador del hallazgo que origina la acción correctiva.</summary>
    public Guid HallazgoId { get; }

    /// <summary>Descripción de la acción correctiva comprometida.</summary>
    public string Accion { get; }

    /// <summary>Usuario responsable de ejecutar la acción comprometida (<c>aud_usuario</c>).</summary>
    public Guid ResponsableId { get; }

    /// <summary>Fecha compromiso opcional acordada para el cumplimiento.</summary>
    public DateOnly? FechaCompromiso { get; }

    /// <summary>Estado vigente del plan (<c>PENDIENTE</c>, <c>EN_CURSO</c> o <c>CUMPLIDO</c>).</summary>
    public string Estado { get; }

    /// <summary>Indica si el plan ya alcanzó el estado terminal <c>CUMPLIDO</c>.</summary>
    public bool EstaCumplido => string.Equals(Estado, EstadoCumplido, StringComparison.Ordinal);

    /// <summary>Crea un nuevo plan de acción en estado <c>PENDIENTE</c> validando sus invariantes.</summary>
    public static Resultado<PlanAccion> Crear(
        Guid hallazgoId,
        string? accion,
        Guid responsableId,
        DateOnly? fechaCompromiso = null,
        Guid? planAccionId = null)
    {
        var id = planAccionId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del plan de acción es obligatorio.");
        }

        if (hallazgoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El hallazgo asociado al plan de acción es obligatorio.");
        }

        if (responsableId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El usuario responsable del plan de acción es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(accion))
        {
            return Error.Funcional(CodigoErrorDatos, "La descripción de la acción comprometida es obligatoria.");
        }

        var accionNorm = accion.Trim();
        if (accionNorm.Length > LongitudMaximaAccion)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                $"La descripción de la acción supera los {LongitudMaximaAccion} caracteres permitidos.");
        }

        return new PlanAccion(id, hallazgoId, accionNorm, responsableId, fechaCompromiso, EstadoPendiente);
    }

    /// <summary>Reconstruye un plan de acción desde persistencia.</summary>
    public static PlanAccion Reconstruir(
        Guid planAccionId,
        Guid hallazgoId,
        string accion,
        Guid responsableId,
        DateOnly? fechaCompromiso,
        string estado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accion);
        ArgumentException.ThrowIfNullOrWhiteSpace(estado);

        var estadoNorm = estado.Trim().ToUpperInvariant();
        if (!EstadosPermitidos.Contains(estadoNorm))
        {
            throw new ArgumentException($"Estado de plan de acción no reconocido: '{estado}'.", nameof(estado));
        }

        return new PlanAccion(
            planAccionId,
            hallazgoId,
            accion.Trim(),
            responsableId,
            fechaCompromiso,
            estadoNorm);
    }

    /// <summary>
    /// Registra un seguimiento de avance y transiciona el estado del plan según <c>ES-18</c>,
    /// exigiendo verificación independiente por un auditor (<c>DEC-103</c>) para cerrar como <c>CUMPLIDO</c>.
    /// </summary>
    public Resultado<ResultadoSeguimientoPlan> Seguir(
        DateOnly fecha,
        string? avance,
        Guid? verificadoPor,
        IReadOnlyCollection<string>? rolesVerificador = null,
        Guid? seguimientoId = null)
    {
        if (EstaCumplido)
        {
            return Error.Funcional(
                CodigoErrorTransicion,
                "El plan de acción ya se encuentra en estado CUMPLIDO y no admite más seguimientos.");
        }

        if (verificadoPor.HasValue && verificadoPor.Value == ResponsableId)
        {
            return Error.Funcional(
                CodigoErrorIndependencia,
                "El responsable del plan de acción no puede verificar ni cerrar su propio cumplimiento.");
        }

        if (rolesVerificador is not null)
        {
            if (!rolesVerificador.Contains(Auditor.RolAuditor, StringComparer.Ordinal))
            {
                return Error.Funcional(
                    CodigoErrorIndependencia,
                    "Solo un usuario con rol Auditor puede verificar seguimientos de planes de acción.");
            }

            var independencia = Auditor.ValidarIndependencia(rolesVerificador);
            if (independencia.EsFallo)
            {
                return independencia.Error;
            }
        }

        var seguimientoRes = SeguimientoPlanAccion.Crear(
            PlanAccionId,
            fecha,
            avance,
            verificadoPor,
            seguimientoId);
        if (seguimientoRes.EsFallo)
        {
            return seguimientoRes.Error;
        }

        var seguimiento = seguimientoRes.Valor;
        if (string.Equals(seguimiento.Avance, SeguimientoPlanAccion.AvanceCumplido, StringComparison.Ordinal))
        {
            if (!verificadoPor.HasValue || rolesVerificador is null || rolesVerificador.Count == 0)
            {
                return Error.Funcional(
                    CodigoErrorIndependencia,
                    "El cierre de un plan de acción requiere verificación de un auditor independiente con rol acreditado.");
            }
        }

        var nuevoEstado = seguimiento.Avance switch
        {
            SeguimientoPlanAccion.AvanceSinAvance => Estado,
            SeguimientoPlanAccion.AvanceParcial => EstadoEnCurso,
            SeguimientoPlanAccion.AvanceCumplido => EstadoCumplido,
            _ => Estado,
        };

        var planActualizado = new PlanAccion(
            PlanAccionId,
            HallazgoId,
            Accion,
            ResponsableId,
            FechaCompromiso,
            nuevoEstado);

        return new ResultadoSeguimientoPlan(planActualizado, seguimiento);
    }
}

/// <summary>
/// Registro de seguimiento periódico sobre un plan de acción (<c>aud_seguimiento</c>, <c>SCRUM-120</c>).
/// Registro inmutable una vez persistido.
/// </summary>
public sealed class SeguimientoPlanAccion
{
    public const string AvanceSinAvance = "SIN_AVANCE";
    public const string AvanceParcial = "PARCIAL";
    public const string AvanceCumplido = "CUMPLIDO";

    public const string CodigoErrorDatos = "E-AUD-DATOS-SEGUIMIENTO";

    private static readonly HashSet<string> AvancesPermitidos = new(StringComparer.Ordinal)
    {
        AvanceSinAvance,
        AvanceParcial,
        AvanceCumplido,
    };

    private SeguimientoPlanAccion(
        Guid seguimientoId,
        Guid planAccionId,
        DateOnly fecha,
        string avance,
        Guid? verificadoPor)
    {
        SeguimientoId = seguimientoId;
        PlanAccionId = planAccionId;
        Fecha = fecha;
        Avance = avance;
        VerificadoPor = verificadoPor;
    }

    /// <summary>Identificador único UUID v7 del seguimiento.</summary>
    public Guid SeguimientoId { get; }

    /// <summary>Identificador del plan de acción al que pertenece.</summary>
    public Guid PlanAccionId { get; }

    /// <summary>Fecha de registro del avance.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Nivel de avance verificado (<c>SIN_AVANCE</c>, <c>PARCIAL</c> o <c>CUMPLIDO</c>).</summary>
    public string Avance { get; }

    /// <summary>Usuario auditor que verificó el avance (<c>aud_usuario</c>).</summary>
    public Guid? VerificadoPor { get; }

    /// <summary>Crea un registro de seguimiento validando sus invariantes.</summary>
    public static Resultado<SeguimientoPlanAccion> Crear(
        Guid planAccionId,
        DateOnly fecha,
        string? avance,
        Guid? verificadoPor = null,
        Guid? seguimientoId = null)
    {
        var id = seguimientoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del seguimiento es obligatorio.");
        }

        if (planAccionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El plan de acción asociado al seguimiento es obligatorio.");
        }

        if (fecha == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha del seguimiento es obligatoria.");
        }

        var avanceNorm = string.IsNullOrWhiteSpace(avance) ? null : avance.Trim().ToUpperInvariant();
        if (avanceNorm is null || !AvancesPermitidos.Contains(avanceNorm))
        {
            return Error.Funcional(CodigoErrorDatos, "El avance debe ser SIN_AVANCE, PARCIAL o CUMPLIDO.");
        }

        if (verificadoPor.HasValue && verificadoPor.Value == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del verificador no puede ser un UUID vacío.");
        }

        return new SeguimientoPlanAccion(id, planAccionId, fecha, avanceNorm, verificadoPor);
    }

    /// <summary>Reconstruye un seguimiento desde persistencia.</summary>
    public static SeguimientoPlanAccion Reconstruir(
        Guid seguimientoId,
        Guid planAccionId,
        DateOnly fecha,
        string avance,
        Guid? verificadoPor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(avance);

        return new SeguimientoPlanAccion(
            seguimientoId,
            planAccionId,
            fecha,
            avance.Trim().ToUpperInvariant(),
            verificadoPor);
    }
}
