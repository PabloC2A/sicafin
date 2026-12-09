using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.RiesgoCrediticio;

namespace SICAFIN.Aplicacion.Puertos.AuditoriaInterna;

/// <summary>
/// Puerto de persistencia y consulta de cartera para revisión independiente
/// (<c>cre_revision_cartera</c>, <c>cre_revision_expediente</c> y fuentes crediticias;
/// <c>SCRUM-121 / CU-D14.3</c>, <c>ADR-035</c>).
/// </summary>
public interface IRevisionCarteraRepositorio
{
    /// <summary>Verifica si existen créditos concedidos en el período especificado.</summary>
    Task<bool> ExistenCreditosConcedidosEnPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaDesde,
        DateOnly fechaHasta,
        CancellationToken ct = default);

    /// <summary>Lista los créditos con expediente concedidos en el período para selección de muestra.</summary>
    Task<IReadOnlyList<CandidatoMuestraCartera>> ListarCandidatosMuestraPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaDesde,
        DateOnly fechaHasta,
        CancellationToken ct = default);

    /// <summary>Obtiene información de riesgo de los expedientes indicados.</summary>
    Task<IReadOnlyList<CandidatoMuestraCartera>> ObtenerCandidatosPorExpedientes(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<Guid> expedienteIds,
        CancellationToken ct = default);

    /// <summary>Obtiene cortes vigentes o cartera activa a la fecha de corte para calcular indicadores.</summary>
    Task<IReadOnlyList<CorteIndicadorCartera>> ListarCortesParaIndicadores(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Inserta una cabecera de revisión de cartera en <c>cre_revision_cartera</c>.</summary>
    Task InsertarRevisionCartera(
        ITransaccionUnidadDeTrabajo transaccion,
        RevisionCartera revision,
        CancellationToken ct = default);

    /// <summary>Inserta el resultado de un expediente revisado en <c>cre_revision_expediente</c>.</summary>
    Task InsertarRevisionExpediente(
        ITransaccionUnidadDeTrabajo transaccion,
        RevisionExpediente expediente,
        CancellationToken ct = default);

    /// <summary>Obtiene una revisión de cartera junto con los expedientes de su muestra.</summary>
    Task<RevisionCartera?> ObtenerRevisionCarteraPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid revisionCarteraId,
        CancellationToken ct = default);
}
