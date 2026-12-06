using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>
/// Puerto de persistencia de alertas de lavado en <c>pla_alerta_lavado</c> y resolución de
/// oficial de cumplimiento vigente, señal de alerta y contraparte (<c>SCRUM-84</c>, <c>ADR-035</c>).
/// </summary>
public interface IAlertaLavadoRepositorio
{
    /// <summary>Obtiene el identificador del oficial de cumplimiento vigente en <paramref name="fecha"/>.</summary>
    Task<Guid?> ObtenerOficialCumplimientoVigente(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de la señal de alerta configurada en <c>pla_senal_alerta</c> por código exacto.</summary>
    Task<Guid?> ObtenerSenalAlertaPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Resuelve la contraparte vigente de una persona, si ya fue registrada.</summary>
    Task<Guid?> ObtenerContrapartePorPersona(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Resuelve la contraparte vigente de un socio, si ya fue registrada.</summary>
    Task<Guid?> ObtenerContrapartePorSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Inserta una alerta en <c>pla_alerta_lavado</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        AlertaLavado alerta,
        CancellationToken ct = default);

    /// <summary>Consulta una alerta registrada en <c>pla_alerta_lavado</c> por su identificador.</summary>
    Task<AlertaLavado?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid alertaLavadoId,
        CancellationToken ct = default);
}
