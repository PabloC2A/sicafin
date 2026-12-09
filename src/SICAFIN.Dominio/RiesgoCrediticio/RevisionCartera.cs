using SICAFIN.Dominio.AuditoriaInterna;

using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.RiesgoCrediticio;

/// <summary>
/// Crédito y expediente candidato para muestreo en una revisión independiente de cartera
/// (<c>cre_credito</c>, <c>cre_solicitud_credito</c>, <c>cre_expediente_credito</c>,
/// <c>cre_excepcion_credito</c>, <c>cre_aprobacion_credito</c>; <c>SCRUM-121 / CU-D14.3</c>).
/// </summary>
public sealed record CandidatoMuestraCartera(
    Guid CreditoId,
    Guid ExpedienteCreditoId,
    string NumeroOperacion,
    Guid SocioId,
    DateOnly FechaConcesion,
    long SaldoCapital,
    long DiasMora,
    string EstadoCartera,
    string EstadoExpediente,
    bool EsVinculado,
    int CantidadExcepciones,
    bool TieneConflictoInteresAprobacion);

/// <summary>
/// Resultado del análisis determinista de factores de riesgo sobre un expediente candidato
/// (créditos vinculados, conflicto de interés, excepciones de política, morosidad y expediente incompleto).
/// </summary>
public sealed record EvaluacionExpedienteMuestra(
    Guid ExpedienteCreditoId,
    Guid CreditoId,
    string NumeroOperacion,
    string ResultadoSugerido,
    bool EsVinculado,
    bool TieneExcepciones,
    bool TieneMorosidad,
    bool ExpedienteIncompleto,
    bool TieneConflictoInteresAprobacion,
    IReadOnlyList<string> HallazgosDetectados,
    string ResumenHallazgos);

/// <summary>
/// Datos agregados de corte o cartera activa usados para calcular indicadores de morosidad ampliada
/// y cobertura de provisiones con aritmética entera (<see cref="long"/>).
/// </summary>
public sealed record CorteIndicadorCartera(
    long SaldoTotal,
    long CarteraImproductiva,
    long ProvisionRequerida,
    long ProvisionConstituida);

/// <summary>
/// Indicadores consolidados de revisión de cartera en millonésimas de porcentaje
/// (<c>1_000_000</c> = <c>1 %</c>, <c>100_000_000</c> = <c>100 %</c>).
/// </summary>
public sealed record IndicadoresRevisionCartera(
    long MorosidadAmpliada,
    long CoberturaProvisiones);

/// <summary>
/// Detalle inmutable de la revisión de un expediente dentro de una revisión de cartera
/// (<c>cre_revision_expediente</c>, <c>SCRUM-121 / CU-D14.3</c>).
/// </summary>
public sealed class RevisionExpediente
{
    private const int LongitudMaximaObservaciones = 2000;

    private static readonly HashSet<string> ResultadosPermitidos = new(StringComparer.Ordinal)
    {
        RevisionCartera.ResultadoConforme,
        RevisionCartera.ResultadoObservado,
    };

    private RevisionExpediente(
        Guid revisionCarteraId,
        Guid expedienteCreditoId,
        string resultado,
        string? observaciones)
    {
        RevisionCarteraId = revisionCarteraId;
        ExpedienteCreditoId = expedienteCreditoId;
        Resultado = resultado;
        Observaciones = observaciones;
    }

    /// <summary>Identificador de la revisión de cartera a la que pertenece.</summary>
    public Guid RevisionCarteraId { get; }

    /// <summary>Identificador del expediente de crédito revisado (<c>cre_expediente_credito</c>).</summary>
    public Guid ExpedienteCreditoId { get; }

    /// <summary>Resultado dictaminado por el auditor (<c>CONFORME</c> o <c>OBSERVADO</c>).</summary>
    public string Resultado { get; }

    /// <summary>Observaciones documentadas del examen del expediente.</summary>
    public string? Observaciones { get; }

    /// <summary>Crea y valida el resultado de revisión de un expediente de la muestra.</summary>
    public static Resultado<RevisionExpediente> Crear(
        Guid revisionCarteraId,
        Guid expedienteCreditoId,
        string? resultado,
        string? observaciones)
    {
        if (revisionCarteraId == Guid.Empty)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorExpediente,
                "La revisión de cartera asociada al expediente es obligatoria.");
        }

        if (expedienteCreditoId == Guid.Empty)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorExpediente,
                "El identificador del expediente de crédito es obligatorio.");
        }

        var resultadoNorm = string.IsNullOrWhiteSpace(resultado) ? null : resultado.Trim().ToUpperInvariant();
        if (resultadoNorm is null || !ResultadosPermitidos.Contains(resultadoNorm))
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorExpediente,
                "El resultado de revisión del expediente debe ser CONFORME u OBSERVADO.");
        }

        var obsNorm = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim();
        if (obsNorm is not null && obsNorm.Length > LongitudMaximaObservaciones)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorExpediente,
                $"Las observaciones del expediente superan los {LongitudMaximaObservaciones} caracteres permitidos.");
        }

        if (string.Equals(resultadoNorm, RevisionCartera.ResultadoObservado, StringComparison.Ordinal)
            && obsNorm is null)
        {
            return Error.Funcional(
                RevisionCartera.CodigoErrorExpediente,
                "Un expediente OBSERVADO requiere documentar las observaciones del hallazgo de cartera.");
        }

        return new RevisionExpediente(revisionCarteraId, expedienteCreditoId, resultadoNorm, obsNorm);
    }

    /// <summary>Reconstruye un detalle de revisión de expediente desde persistencia.</summary>
    public static RevisionExpediente Reconstruir(
        Guid revisionCarteraId,
        Guid expedienteCreditoId,
        string resultado,
        string? observaciones)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resultado);

        var resultadoNorm = resultado.Trim().ToUpperInvariant();
        if (!ResultadosPermitidos.Contains(resultadoNorm))
        {
            throw new ArgumentException($"Resultado de revisión no reconocido: '{resultado}'.", nameof(resultado));
        }

        return new RevisionExpediente(
            revisionCarteraId,
            expedienteCreditoId,
            resultadoNorm,
            string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim());
    }
}

/// <summary>
/// Agregado raíz de revisión periódica e independiente de la cartera de créditos
/// (<c>cre_revision_cartera</c> y detalle <c>cre_revision_expediente</c>; <c>SCRUM-121 / CU-D14.3</c>).
/// </summary>
public sealed class RevisionCartera
{
    public const string PeriodicidadMensual = "MENSUAL";
    public const string PeriodicidadTrimestral = "TRIMESTRAL";

    public const string ResultadoConforme = "CONFORME";
    public const string ResultadoObservado = "OBSERVADO";

    public const long MaximoPorcentajeMorosidad = 100_000_000L;
    public const long MaximoPorcentajePermitido = 999_999_999L;

    public const string CodigoErrorDatos = "E-AUD-DATOS-REVISION-CARTERA";
    public const string CodigoErrorExpediente = "E-AUD-DATOS-REVISION-EXPEDIENTE";
    public const string CodigoErrorSinCreditos = "E-AUD-CARTERA-SIN-CREDITOS";
    public const string CodigoErrorMuestra = "E-AUD-MUESTRA-CARTERA";
    public const string CodigoErrorIndependencia = Auditor.CodigoErrorIndependencia;

    private const int LongitudMaximaConclusiones = 2000;
    private const decimal MillonesimasPorCienPorCiento = 100_000_000m;

    private static readonly HashSet<string> PeriodicidadesPermitidas = new(StringComparer.Ordinal)
    {
        PeriodicidadMensual,
        PeriodicidadTrimestral,
    };

    private static readonly HashSet<string> EstadosCarteraImproductiva = new(StringComparer.Ordinal)
    {
        "NO_DEVENGA",
        "VENCIDA",
        "CASTIGADA",
    };

    private readonly List<RevisionExpediente> _expedientes = [];

    private RevisionCartera(
        Guid revisionCarteraId,
        string periodicidad,
        DateOnly fechaCorte,
        long morosidadAmpliada,
        long coberturaProvisiones,
        string conclusiones,
        Guid revisadoPor,
        IEnumerable<RevisionExpediente>? expedientes = null)
    {
        RevisionCarteraId = revisionCarteraId;
        Periodicidad = periodicidad;
        FechaCorte = fechaCorte;
        MorosidadAmpliada = morosidadAmpliada;
        CoberturaProvisiones = coberturaProvisiones;
        Conclusiones = conclusiones;
        RevisadoPor = revisadoPor;

        if (expedientes is not null)
        {
            _expedientes.AddRange(expedientes);
        }
    }

    /// <summary>Identificador único UUID v7 de la revisión de cartera.</summary>
    public Guid RevisionCarteraId { get; }

    /// <summary>Periodicidad normativa de la revisión (<c>MENSUAL</c> o <c>TRIMESTRAL</c>).</summary>
    public string Periodicidad { get; }

    /// <summary>Fecha de corte evaluada.</summary>
    public DateOnly FechaCorte { get; }

    /// <summary>Morosidad ampliada en millonésimas de porcentaje (<c>100_000_000</c> = <c>100 %</c>).</summary>
    public long MorosidadAmpliada { get; }

    /// <summary>Cobertura de provisiones en millonésimas de porcentaje (<c>100_000_000</c> = <c>100 %</c>).</summary>
    public long CoberturaProvisiones { get; }

    /// <summary>Conclusiones generales emitidas por el auditor sobre la muestra revisada.</summary>
    public string Conclusiones { get; }

    /// <summary>Usuario auditor que ejecutó y suscribió la revisión (<c>aud_usuario</c>).</summary>
    public Guid RevisadoPor { get; }

    /// <summary>Expedientes evaluados en la muestra de esta revisión.</summary>
    public IReadOnlyList<RevisionExpediente> Expedientes => _expedientes.AsReadOnly();

    /// <summary>Valida que el auditor mantenga independencia estricta (<c>DEC-103</c>).</summary>
    public static Resultado ValidarIndependencia(IReadOnlyCollection<string> roles) =>
        Auditor.ValidarIndependencia(roles);

    /// <summary>Crea una nueva revisión de cartera validando sus invariantes normativas.</summary>
    public static Resultado<RevisionCartera> Crear(
        string? periodicidad,
        DateOnly fechaCorte,
        long morosidadAmpliada,
        long coberturaProvisiones,
        string? conclusiones,
        Guid revisadoPor,
        Guid? revisionCarteraId = null)
    {
        var id = revisionCarteraId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la revisión de cartera es obligatorio.");
        }

        if (revisadoPor == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El auditor revisor es obligatorio.");
        }

        var periodicidadNorm = string.IsNullOrWhiteSpace(periodicidad) ? null : periodicidad.Trim().ToUpperInvariant();
        if (periodicidadNorm is null || !PeriodicidadesPermitidas.Contains(periodicidadNorm))
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La periodicidad de la revisión de cartera debe ser MENSUAL o TRIMESTRAL.");
        }

        if (morosidadAmpliada < 0 || morosidadAmpliada > MaximoPorcentajeMorosidad)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La morosidad ampliada debe estar entre 0 % y 100 % (en millonésimas de porcentaje).");
        }

        if (coberturaProvisiones < 0 || coberturaProvisiones > MaximoPorcentajePermitido)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La cobertura de provisiones debe ser no negativa y no superar el límite permitido.");
        }

        if (string.IsNullOrWhiteSpace(conclusiones))
        {
            return Error.Funcional(CodigoErrorDatos, "Las conclusiones de la revisión de cartera son obligatorias.");
        }

        var conclusionesNorm = conclusiones.Trim();
        if (conclusionesNorm.Length > LongitudMaximaConclusiones)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                $"Las conclusiones superan los {LongitudMaximaConclusiones} caracteres permitidos.");
        }

        return new RevisionCartera(
            id,
            periodicidadNorm,
            fechaCorte,
            morosidadAmpliada,
            coberturaProvisiones,
            conclusionesNorm,
            revisadoPor);
    }

    /// <summary>Reconstruye una revisión de cartera con sus expedientes desde persistencia.</summary>
    public static RevisionCartera Reconstruir(
        Guid revisionCarteraId,
        string periodicidad,
        DateOnly fechaCorte,
        long morosidadAmpliada,
        long coberturaProvisiones,
        string conclusiones,
        Guid revisadoPor,
        IEnumerable<RevisionExpediente>? expedientes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(periodicidad);
        ArgumentException.ThrowIfNullOrWhiteSpace(conclusiones);

        var periodicidadNorm = periodicidad.Trim().ToUpperInvariant();
        if (!PeriodicidadesPermitidas.Contains(periodicidadNorm))
        {
            throw new ArgumentException($"Periodicidad no reconocida: '{periodicidad}'.", nameof(periodicidad));
        }

        return new RevisionCartera(
            revisionCarteraId,
            periodicidadNorm,
            fechaCorte,
            morosidadAmpliada,
            coberturaProvisiones,
            conclusiones.Trim(),
            revisadoPor,
            expedientes);
    }

    /// <summary>
    /// Registra el examen de un expediente dentro de esta revisión (<c>RevisionCartera.revisarExpediente</c>,
    /// <c>SCRUM-121 / CU-D14.3</c>), impidiendo duplicados en la misma muestra.
    /// </summary>
    public Resultado<RevisionExpediente> RevisarExpediente(
        Guid expedienteCreditoId,
        string? resultado,
        string? observaciones = null)
    {
        if (_expedientes.Any(e => e.ExpedienteCreditoId == expedienteCreditoId))
        {
            return Error.Funcional(
                CodigoErrorExpediente,
                "El expediente indicado ya fue incluido en la muestra de esta revisión.");
        }

        var creado = RevisionExpediente.Crear(RevisionCarteraId, expedienteCreditoId, resultado, observaciones);
        if (creado.EsFallo)
        {
            return creado.Error;
        }

        _expedientes.Add(creado.Valor);
        return creado.Valor;
    }

    /// <summary>
    /// Calcula los indicadores de morosidad ampliada y cobertura de provisiones en millonésimas
    /// de porcentaje usando redondeo <see cref="MidpointRounding.AwayFromZero"/>.
    /// </summary>
    public static IndicadoresRevisionCartera CalcularIndicadores(IReadOnlyList<CorteIndicadorCartera> cortes)
    {
        ArgumentNullException.ThrowIfNull(cortes);

        if (cortes.Count == 0)
        {
            return new IndicadoresRevisionCartera(0L, 0L);
        }

        long saldoTotal = 0;
        long carteraImproductiva = 0;
        long provisionRequerida = 0;
        long provisionConstituida = 0;

        foreach (var corte in cortes)
        {
            saldoTotal = checked(saldoTotal + Math.Max(0L, corte.SaldoTotal));
            carteraImproductiva = checked(carteraImproductiva + Math.Max(0L, corte.CarteraImproductiva));
            provisionRequerida = checked(provisionRequerida + Math.Max(0L, corte.ProvisionRequerida));
            provisionConstituida = checked(provisionConstituida + Math.Max(0L, corte.ProvisionConstituida));
        }

        var morosidad = saldoTotal <= 0
            ? 0L
            : Math.Clamp(
                (long)Math.Round(
                    carteraImproductiva * MillonesimasPorCienPorCiento / saldoTotal,
                    0,
                    MidpointRounding.AwayFromZero),
                0L,
                MaximoPorcentajeMorosidad);

        long cobertura;
        if (provisionRequerida > 0)
        {
            cobertura = Math.Clamp(
                (long)Math.Round(
                    provisionConstituida * MillonesimasPorCienPorCiento / provisionRequerida,
                    0,
                    MidpointRounding.AwayFromZero),
                0L,
                MaximoPorcentajePermitido);
        }
        else if (carteraImproductiva > 0)
        {
            cobertura = Math.Clamp(
                (long)Math.Round(
                    provisionConstituida * MillonesimasPorCienPorCiento / carteraImproductiva,
                    0,
                    MidpointRounding.AwayFromZero),
                0L,
                MaximoPorcentajePermitido);
        }
        else
        {
            cobertura = provisionConstituida > 0 ? MaximoPorcentajeMorosidad : 0L;
        }

        return new IndicadoresRevisionCartera(morosidad, cobertura);
    }

    /// <summary>
    /// Evalúa de forma determinista las alertas de cartera de un candidato (créditos vinculados,
    /// conflicto de interés en aprobación, excepciones de política, morosidad y expediente incompleto).
    /// </summary>
    public static EvaluacionExpedienteMuestra EvaluarExpedienteMuestra(CandidatoMuestraCartera candidato)
    {
        ArgumentNullException.ThrowIfNull(candidato);

        var hallazgos = new List<string>();
        var estadoCartera = candidato.EstadoCartera?.Trim().ToUpperInvariant() ?? string.Empty;
        var estadoExpediente = candidato.EstadoExpediente?.Trim().ToUpperInvariant() ?? string.Empty;

        if (candidato.EsVinculado)
        {
            hallazgos.Add("Crédito vinculado sujeto a control de cupos y aprobación independiente.");
        }

        if (candidato.TieneConflictoInteresAprobacion)
        {
            hallazgos.Add("Aprobación de crédito registra conflicto de interés declarado.");
        }

        var tieneExcepciones = candidato.CantidadExcepciones > 0;
        if (tieneExcepciones)
        {
            hallazgos.Add($"Operación aprobada con {candidato.CantidadExcepciones} excepción(es) de política crediticia.");
        }

        var tieneMorosidad = candidato.DiasMora > 0 || EstadosCarteraImproductiva.Contains(estadoCartera);
        if (tieneMorosidad)
        {
            hallazgos.Add($"Cartera con morosidad ({candidato.DiasMora} días de mora, estado {estadoCartera}).");
        }

        var expedienteIncompleto = string.Equals(estadoExpediente, "INCOMPLETO", StringComparison.Ordinal);
        if (expedienteIncompleto)
        {
            hallazgos.Add("Expediente físico o digital incompleto.");
        }

        var resultadoSugerido = hallazgos.Count > 0 ? ResultadoObservado : ResultadoConforme;
        var resumen = string.Join(" ", hallazgos);

        return new EvaluacionExpedienteMuestra(
            candidato.ExpedienteCreditoId,
            candidato.CreditoId,
            candidato.NumeroOperacion,
            resultadoSugerido,
            candidato.EsVinculado,
            tieneExcepciones,
            tieneMorosidad,
            expedienteIncompleto,
            candidato.TieneConflictoInteresAprobacion,
            hallazgos,
            resumen);
    }

    /// <summary>
    /// Selecciona una muestra determinista priorizando operaciones de mayor riesgo auditor:
    /// vinculados, conflicto de interés, excepciones, morosidad, expedientes incompletos y saldo.
    /// </summary>
    public static IReadOnlyList<CandidatoMuestraCartera> SeleccionarMuestra(
        IReadOnlyList<CandidatoMuestraCartera> universo,
        int tamanoMuestra)
    {
        ArgumentNullException.ThrowIfNull(universo);

        if (tamanoMuestra <= 0 || universo.Count == 0)
        {
            return [];
        }

        return universo
            .OrderByDescending(CalcularPuntajeRiesgo)
            .ThenByDescending(c => c.DiasMora)
            .ThenByDescending(c => c.SaldoCapital)
            .ThenBy(c => c.ExpedienteCreditoId)
            .Take(Math.Min(tamanoMuestra, universo.Count))
            .ToArray();
    }

    private static int CalcularPuntajeRiesgo(CandidatoMuestraCartera c)
    {
        var eval = EvaluarExpedienteMuestra(c);
        var puntaje = 0;
        if (eval.EsVinculado)
        {
            puntaje += 8;
        }

        if (eval.TieneConflictoInteresAprobacion)
        {
            puntaje += 8;
        }

        if (eval.TieneExcepciones)
        {
            puntaje += 4;
        }

        if (eval.ExpedienteIncompleto)
        {
            puntaje += 4;
        }

        if (eval.TieneMorosidad)
        {
            puntaje += 2;
        }

        return puntaje;
    }
}
