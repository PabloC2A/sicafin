using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Resumen de evaluación de cumplimiento (<c>reg_evaluacion_cumplimiento</c>).</summary>
public sealed record EvaluacionCumplimientoResumen(
    Guid EvaluacionId,
    Guid ReglaId,
    Guid? TransaccionId,
    DateOnly FechaCorte,
    long ValorMedido,
    long ValorLimite,
    string Resultado);

/// <summary>Proyección detallada de una alerta de cumplimiento con su regla y evaluación vigente.</summary>
public sealed record AlertaCumplimientoDetalle(
    AlertaCumplimiento Alerta,
    Guid ReglaId,
    string CodigoRegla,
    string DescripcionRegla,
    string SeveridadRegla,
    DateOnly FechaCorteEvaluacion,
    long ValorMedido,
    long ValorLimite,
    string ResultadoEvaluacion);

/// <summary>
/// Puerto de persistencia para <see cref="AlertaCumplimiento"/> (<c>reg_alerta_cumplimiento</c>;
/// <c>CU-D12.8</c>, <c>SCRUM-145</c>).
/// </summary>
public interface IAlertaCumplimientoRepositorio
{
    Task<AlertaCumplimiento?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid alertaCumplimientoId,
        CancellationToken ct = default);

    Task<IReadOnlyList<AlertaCumplimientoDetalle>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        EstadoAlertaCumplimiento? estado,
        Guid? responsableId,
        Guid? reglaId,
        int limite = 200,
        CancellationToken ct = default);

    Task<EvaluacionCumplimientoResumen?> ObtenerEvaluacionPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid evaluacionId,
        CancellationToken ct = default);

    Task<EvaluacionCumplimientoResumen?> ObtenerUltimaEvaluacionPorRegla(
        ITransaccionUnidadDeTrabajo tx,
        Guid reglaId,
        CancellationToken ct = default);

    Task<bool> ExisteUsuarioActivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid usuarioId,
        CancellationToken ct = default);

    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo tx,
        Guid archivoId,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        AlertaCumplimiento alerta,
        CancellationToken ct = default);

    Task ActualizarGestion(
        ITransaccionUnidadDeTrabajo tx,
        AlertaCumplimiento alerta,
        CancellationToken ct = default);
}
