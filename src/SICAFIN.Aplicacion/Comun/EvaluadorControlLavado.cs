using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Datos de un rechazo por control de lavado o tope RESU capturados antes de deshacer la
/// transacción principal para registrar la alerta PLA en transacción secuencial independiente.
/// </summary>
public sealed record RechazoControlLavadoPendiente(
    bool EsTopeResu,
    Guid? PersonaId,
    Guid? SocioId,
    DateOnly FechaOperativa,
    Dinero Monto,
    string CodigoSenalPla,
    string Motivo);

/// <summary>
/// Colaborador transversal que elimina la duplicación de <c>RechazoPlaPendiente</c> y del
/// registro secuencial de alertas PLA tras un rechazo de efectivo o tope RESU.
/// </summary>
public sealed class EvaluadorControlLavado
{
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly VerificarLimites _verificarLimites;

    /// <summary>Inicializa el evaluador transversal de control de lavado.</summary>
    public EvaluadorControlLavado(
        IUnidadDeTrabajo unidadDeTrabajo,
        ServicioControlLavadoEnEfectivo controlLavado,
        VerificarLimites verificarLimites)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(controlLavado);
        ArgumentNullException.ThrowIfNull(verificarLimites);

        _unidadDeTrabajo = unidadDeTrabajo;
        _controlLavado = controlLavado;
        _verificarLimites = verificarLimites;
    }

    /// <summary>
    /// Construye un <see cref="RechazoControlLavadoPendiente"/> a partir de una evaluación rechazada
    /// cuando corresponde dejar constancia secuencial en alertas PLA.
    /// </summary>
    public static RechazoControlLavadoPendiente? CrearRechazoPendiente(
        EvaluacionControlEfectivoEnTransaccion evaluacion,
        Guid? socioId,
        Dinero monto)
    {
        ArgumentNullException.ThrowIfNull(evaluacion);

        if (evaluacion.Permitida)
        {
            return null;
        }

        var esResu = evaluacion.RechazoPorResu
            || string.Equals(evaluacion.CodigoRechazo, "E-REG-LIMITE-RESU", StringComparison.Ordinal);
        var codigoSenal = string.IsNullOrWhiteSpace(evaluacion.CodigoSenalPla)
            ? (esResu ? "TOPE_RESU" : "EFECTIVO_MAXIMO")
            : evaluacion.CodigoSenalPla;

        return new RechazoControlLavadoPendiente(
            EsTopeResu: esResu,
            PersonaId: evaluacion.PersonaId == Guid.Empty ? null : evaluacion.PersonaId,
            SocioId: socioId,
            FechaOperativa: evaluacion.FechaOperativa,
            Monto: monto,
            CodigoSenalPla: codigoSenal,
            Motivo: evaluacion.Mensaje);
    }

    /// <summary>
    /// Registra la alerta PLA en una transacción independiente tras el rollback de la operación rechazada.
    /// </summary>
    public async Task RegistrarAlertaSecuencialAsync(
        RechazoControlLavadoPendiente rechazo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rechazo);

        if (rechazo.EsTopeResu && rechazo.SocioId is { } socioId)
        {
            await _verificarLimites
                .RegistrarAlertaRechazoTopeResu(
                    socioId,
                    rechazo.FechaOperativa,
                    rechazo.Monto,
                    rechazo.Motivo,
                    comandoId: null,
                    ct)
                .ConfigureAwait(false);
            return;
        }

        await using var txSecuencial = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        await _controlLavado
            .RegistrarAlertaRechazoEnSecuencial(
                txSecuencial,
                new RegistrarAlertaRechazoEfectivoComando(
                    rechazo.PersonaId,
                    rechazo.SocioId,
                    rechazo.FechaOperativa,
                    rechazo.Monto.Centavos,
                    rechazo.CodigoSenalPla,
                    rechazo.Motivo,
                    ComandoId: null),
                ct)
            .ConfigureAwait(false);
    }
}
