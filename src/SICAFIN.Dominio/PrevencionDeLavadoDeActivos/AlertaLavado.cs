using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>
/// Alerta de prevención de lavado de activos registrada en <c>pla_alerta_lavado</c>
/// (<c>SCRUM-84</c>, <c>SD-C2</c>, <c>SEPS-2025-0174</c>).
/// </summary>
public sealed class AlertaLavado
{
    public const string EstadoPendiente = "PENDIENTE";
    public const string EstadoRevisada = "REVISADA";
    public const string EstadoCerrada = "CERRADA";

    public const string DecisionDescartar = "DESCARTAR";
    public const string DecisionSeguimiento = "SEGUIMIENTO";
    public const string DecisionReportar = "REPORTAR";

    public const int LongitudMaximaMotivo = 2000;
    public const int LongitudMaximaAnalisis = 2000;
    public const string CodigoErrorDatos = "E-PLA-ALERTA-DATOS";
    public const string CodigoErrorEstado = "E-PLA-ALERTA-ESTADO";
    public const string CodigoErrorDecision = "E-PLA-ALERTA-DECISION";
    public const string CodigoErrorAnalisis = "E-PLA-ALERTA-ANALISIS";

    private AlertaLavado(
        Guid alertaLavadoId,
        Guid? contraparteId,
        Guid senalId,
        Guid? transaccionId,
        DateOnly fecha,
        Dinero monto,
        string motivo,
        string estado,
        string? analisis,
        DateOnly? fechaRevision,
        string? decision,
        Guid oficialId)
    {
        AlertaLavadoId = alertaLavadoId;
        ContraparteId = contraparteId;
        SenalId = senalId;
        TransaccionId = transaccionId;
        Fecha = fecha;
        Monto = monto;
        Motivo = motivo;
        Estado = estado;
        Analisis = analisis;
        FechaRevision = fechaRevision;
        Decision = decision;
        OficialId = oficialId;
    }

    public Guid AlertaLavadoId { get; }

    public Guid? ContraparteId { get; }

    public Guid SenalId { get; }

    public Guid? TransaccionId { get; }

    public DateOnly Fecha { get; }

    public Dinero Monto { get; }

    public string Motivo { get; }

    public string Estado { get; }

    public string? Analisis { get; }

    public DateOnly? FechaRevision { get; }

    public string? Decision { get; }

    public Guid OficialId { get; }

    /// <summary>
    /// Crea una alerta PLA en estado <c>PENDIENTE</c> asignada al oficial de cumplimiento vigente.
    /// Ninguna alerta PLA retiene fondos del socio (<c>DEC-25</c>, <c>N-09</c>).
    /// </summary>
    public static Resultado<AlertaLavado> CrearPendiente(
        Guid alertaLavadoId,
        Guid? contraparteId,
        Guid senalId,
        Guid? transaccionId,
        DateOnly fecha,
        Dinero monto,
        string? motivo,
        Guid oficialId)
    {
        if (alertaLavadoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la alerta de lavado es obligatorio.");
        }

        if (contraparteId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la contraparte no puede ser vacío.");
        }

        if (senalId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La señal de alerta es obligatoria.");
        }

        if (transaccionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la transacción asociada no puede ser vacío.");
        }

        if (fecha == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha operativa de la alerta es obligatoria.");
        }

        if (monto.Centavos < 0)
        {
            return Error.Funcional(CodigoErrorDatos, "El monto de la alerta no puede ser negativo.");
        }

        if (oficialId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El oficial de cumplimiento vigente es obligatorio.");
        }

        var motivoValido = TextoObligatorio.Validar(motivo, LongitudMaximaMotivo, CodigoErrorDatos, "el motivo de la alerta");
        if (motivoValido.EsFallo)
        {
            return motivoValido.Error;
        }

        return new AlertaLavado(
            alertaLavadoId,
            contraparteId,
            senalId,
            transaccionId,
            fecha,
            monto,
            motivoValido.Valor,
            EstadoPendiente,
            analisis: null,
            fechaRevision: null,
            decision: null,
            oficialId);
    }

    /// <summary>Valida que la decisión del oficial de cumplimiento pertenezca al catálogo permitido.</summary>
    public static Resultado<string> ValidarDecision(string? decision)
    {
        if (string.IsNullOrWhiteSpace(decision))
        {
            return Error.Funcional(
                CodigoErrorDecision,
                "La decisión del oficial de cumplimiento es obligatoria (DESCARTAR, SEGUIMIENTO o REPORTAR).");
        }

        var normalizada = decision.Trim().ToUpperInvariant();
        return normalizada is DecisionDescartar or DecisionSeguimiento or DecisionReportar
            ? normalizada
            : Error.Funcional(
                CodigoErrorDecision,
                "La decisión del oficial de cumplimiento debe ser DESCARTAR, SEGUIMIENTO o REPORTAR.");
    }

    /// <summary>
    /// Registra la revisión y observación del oficial de cumplimiento manteniendo la alerta en estado
    /// <c>REVISADA</c> cuando requiere más información (<c>SCRUM-90</c>, <c>ES-11</c>, <c>DEC-43</c>).
    /// </summary>
    public Resultado<AlertaLavado> Revisar(string? analisis, DateOnly fechaRevision)
    {
        if (Estado == EstadoCerrada)
        {
            return Error.Funcional(
                CodigoErrorEstado,
                "La alerta de lavado ya se encuentra cerrada y no admite nuevas revisiones.");
        }

        if (fechaRevision == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha de revisión de la alerta es obligatoria.");
        }

        if (fechaRevision < Fecha)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La fecha de revisión no puede ser anterior a la fecha de la alerta.");
        }

        var analisisValido = TextoObligatorio.Validar(
            analisis,
            LongitudMaximaAnalisis,
            CodigoErrorAnalisis,
            "el análisis de la alerta");
        if (analisisValido.EsFallo)
        {
            return analisisValido.Error;
        }

        return new AlertaLavado(
            AlertaLavadoId,
            ContraparteId,
            SenalId,
            TransaccionId,
            Fecha,
            Monto,
            Motivo,
            EstadoRevisada,
            analisisValido.Valor,
            fechaRevision,
            decision: null,
            OficialId);
    }

    /// <summary>
    /// Registra la decisión documentada del oficial de cumplimiento y cierra la alerta
    /// (<c>SCRUM-90</c>, <c>ES-11</c>, <c>DEC-43</c>, <c>N-09</c>).
    /// </summary>
    public Resultado<AlertaLavado> Cerrar(string? decision, string? analisis, DateOnly fechaRevision)
    {
        if (Estado == EstadoCerrada)
        {
            return Error.Funcional(CodigoErrorEstado, "La alerta de lavado ya se encuentra cerrada.");
        }

        if (fechaRevision == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha de revisión de la alerta es obligatoria.");
        }

        if (fechaRevision < Fecha)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "La fecha de revisión no puede ser anterior a la fecha de la alerta.");
        }

        var decisionValida = ValidarDecision(decision);
        if (decisionValida.EsFallo)
        {
            return decisionValida.Error;
        }

        string analisisFinal;
        if (!string.IsNullOrWhiteSpace(analisis))
        {
            var analisisValido = TextoObligatorio.Validar(
                analisis,
                LongitudMaximaAnalisis,
                CodigoErrorAnalisis,
                "el análisis de la alerta");
            if (analisisValido.EsFallo)
            {
                return analisisValido.Error;
            }

            analisisFinal = analisisValido.Valor;
        }
        else if (!string.IsNullOrWhiteSpace(Analisis))
        {
            analisisFinal = Analisis;
        }
        else
        {
            return Error.Funcional(
                CodigoErrorAnalisis,
                "Debe documentar el análisis del oficial de cumplimiento antes de cerrar la alerta.");
        }

        return new AlertaLavado(
            AlertaLavadoId,
            ContraparteId,
            SenalId,
            TransaccionId,
            Fecha,
            Monto,
            Motivo,
            EstadoCerrada,
            analisisFinal,
            fechaRevision,
            decisionValida.Valor,
            OficialId);
    }

    /// <summary>
    /// Crea una alerta manual cerrada con decisión <c>REPORTAR</c> cuando el oficial identifica
    /// un patrón sospechoso que no disparó alerta automática (<c>SCRUM-91</c>, <c>CA-4</c>, <c>DEC-43</c>, <c>N-09</c>).
    /// </summary>
    public static Resultado<AlertaLavado> CrearManualCerradaParaReportar(
        Guid alertaLavadoId,
        Guid? contraparteId,
        Guid senalId,
        Guid? transaccionId,
        DateOnly fecha,
        Dinero monto,
        string? motivo,
        string? analisis,
        Guid oficialId)
    {
        var pendiente = CrearPendiente(
            alertaLavadoId,
            contraparteId,
            senalId,
            transaccionId,
            fecha,
            monto,
            motivo,
            oficialId);
        if (pendiente.EsFallo)
        {
            return pendiente.Error;
        }

        return pendiente.Valor.Cerrar(DecisionReportar, analisis ?? motivo, fecha);
    }

    /// <summary>
    /// Genera el <see cref="ReporteRos"/> a partir de una alerta cerrada con decisión <c>REPORTAR</c>
    /// (<c>CU-D11.3</c>, <c>SCRUM-91</c>, <c>DEC-43</c>).
    /// </summary>
    public Resultado<ReporteRos> Reportar(
        Guid rosId,
        DateOnly fechaConocimiento,
        int plazoRosDiasTermino,
        Guid? sesionComiteId = null,
        Guid? reporteEmitidoId = null,
        bool requiereAprobacionComite = false,
        IReadOnlySet<DateOnly>? feriadosVigentes = null)
    {
        if (Estado != EstadoCerrada || Decision != DecisionReportar)
        {
            return Error.Funcional(
                ReporteRos.CodigoErrorPrecondicion,
                "Solo se puede generar un ROS desde una alerta cerrada con la decisión de REPORTAR.");
        }

        if (fechaConocimiento < Fecha)
        {
            return Error.Funcional(
                ReporteRos.CodigoErrorDatos,
                "La fecha de conocimiento del comité no puede ser anterior a la fecha de la alerta.");
        }

        return ReporteRos.Crear(
            rosId,
            AlertaLavadoId,
            fechaConocimiento,
            OficialId,
            plazoRosDiasTermino,
            sesionComiteId,
            reporteEmitidoId,
            requiereAprobacionComite,
            feriadosVigentes);
    }

    /// <summary>Reconstituye una alerta persistida desde <c>pla_alerta_lavado</c>.</summary>
    public static AlertaLavado Reconstituir(
        Guid alertaLavadoId,
        Guid? contraparteId,
        Guid senalId,
        Guid? transaccionId,
        DateOnly fecha,
        Dinero monto,
        string motivo,
        string estado,
        string? analisis,
        DateOnly? fechaRevision,
        string? decision,
        Guid oficialId) =>
        new(
            alertaLavadoId,
            contraparteId,
            senalId,
            transaccionId,
            fecha,
            monto,
            motivo,
            estado,
            analisis,
            fechaRevision,
            decision,
            oficialId);
}
