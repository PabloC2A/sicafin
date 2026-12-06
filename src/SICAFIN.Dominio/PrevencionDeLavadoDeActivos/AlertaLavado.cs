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
    public const string CodigoErrorDatos = "E-PLA-ALERTA-DATOS";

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
