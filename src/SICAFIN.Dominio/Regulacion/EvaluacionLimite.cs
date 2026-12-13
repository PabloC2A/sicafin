using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Regulacion;

/// <summary>Resultado cualitativo de la evaluación de un límite normativo o prudencial.</summary>
public enum NivelEvaluacionLimite
{
    /// <summary>La operación cumple el límite y está por debajo del umbral preventivo del 90 %.</summary>
    Permitido,

    /// <summary>La operación alcanza o supera el 90 % del límite sin sobrepasarlo; devuelve una advertencia sin bloquear. La unidad consumidora la registra y presenta.</summary>
    AlertaNoventaPorCiento,

    /// <summary>La operación incumple el límite vigente y debe bloquearse con mensaje funcional.</summary>
    Bloqueado,
}

/// <summary>Catálogo de límites normativos y prudenciales evaluados por <see cref="ValidadorLimites"/>.</summary>
public enum TipoLimiteNormativo
{
    /// <summary>Tope máximo de activos permitido para el grupo de la caja (<c>TOPE_ACTIVOS</c>).</summary>
    TopeActivos,

    /// <summary>Participación máxima de ahorro por socio respecto a los depósitos totales (<c>PCT_AHO_SOCIO</c>).</summary>
    AhorroPorSocio,

    /// <summary>Participación máxima de crédito por socio respecto a los activos totales (<c>PCT_CRED_SOCIO</c>).</summary>
    CreditoPorSocio,

    /// <summary>Proporción máxima de activos fijos respecto al activo total (<c>PCT_ACT_FIJO</c>).</summary>
    ActivosFijos,

    /// <summary>Restricción legal de operar con una sola oficina autorizada.</summary>
    OficinaUnica,

    /// <summary>Tope de acumulación y saldo para reporte RESU (<c>UMBRAL_RESU</c>).</summary>
    TopeResu,
}

/// <summary>Evaluación individual de un límite normativo o prudencial.</summary>
public sealed record EvaluacionLimite(
    TipoLimiteNormativo Tipo,
    NivelEvaluacionLimite Nivel,
    bool AlertaRepresentanteLegal,
    bool AlertaOficialCumplimiento,
    string? CodigoError,
    string? CodigoSenalPla,
    string Mensaje,
    bool ExcepcionArranqueAplicada = false);

/// <summary>Resultado detallado de la evaluación del límite <c>PCT_AHO_SOCIO</c> y régimen de arranque <c>LIM5_*</c> en depósitos.</summary>
public sealed record EvaluacionDepositoLimite(
    EvaluacionLimite Evaluacion,
    bool AlertaOrganoControl,
    Dinero? MontoMaximoAdmisible,
    string PorcentajeParticipacionSocioTexto);

/// <summary>Resultado agregado de la evaluación de uno o más límites prudenciales.</summary>
public sealed record ResultadoEvaluacionLimites(IReadOnlyList<EvaluacionLimite> Evaluaciones)
{
    /// <summary>Indica si ningún límite evaluado resultó bloqueado.</summary>
    public bool Permitida => Bloqueo is null;

    /// <summary>Indica si el representante legal es destinatario del aviso que registra la unidad consumidora.</summary>
    public bool AlertaRepresentanteLegal => Evaluaciones.Any(static e => e.AlertaRepresentanteLegal);

    /// <summary>Indica si el oficial de cumplimiento es destinatario del aviso que registra la unidad consumidora.</summary>
    public bool AlertaOficialCumplimiento => Evaluaciones.Any(static e => e.AlertaOficialCumplimiento);

    /// <summary>Indica si alguna evaluación generó alerta preventiva o regulatoria.</summary>
    public bool TieneAlertas => AlertaRepresentanteLegal || AlertaOficialCumplimiento;

    /// <summary>Primer límite que bloqueó la operación, o <c>null</c> si fue permitida.</summary>
    public EvaluacionLimite? Bloqueo => Evaluaciones.FirstOrDefault(static e => e.Nivel == NivelEvaluacionLimite.Bloqueado);

    /// <summary>Lista completa de límites que bloquearon la operación.</summary>
    public IReadOnlyList<EvaluacionLimite> Bloqueos =>
        Evaluaciones.Where(static e => e.Nivel == NivelEvaluacionLimite.Bloqueado).ToArray();
}
