using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>
/// Puerto de persistencia de Reportes de Operación Sospechosa en <c>pla_reporte_ros</c>
/// (<c>CU-D11.3</c>, <c>SCRUM-91</c>, <c>ADR-035</c>).
/// </summary>
public interface IReporteRosRepositorio
{
    /// <summary>Inserta un ROS generado en <c>pla_reporte_ros</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReporteRos reporte,
        CancellationToken ct = default);

    /// <summary>Consulta un ROS por su identificador.</summary>
    Task<ReporteRos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid rosId,
        CancellationToken ct = default);

    /// <summary>Consulta el ROS asociado a una alerta de lavado, si ya fue generado.</summary>
    Task<ReporteRos?> ObtenerPorAlertaId(
        ITransaccionUnidadDeTrabajo tx,
        Guid alertaLavadoId,
        CancellationToken ct = default);

    /// <summary>Registra la fecha de envío manual, número de recepción UAFE y sesión del comité.</summary>
    Task<bool> RegistrarEnvioManual(
        ITransaccionUnidadDeTrabajo tx,
        ReporteRos reporte,
        CancellationToken ct = default);

    /// <summary>Lista reportes ROS para el oficial de cumplimiento o revisión evaluadora del auditor.</summary>
    Task<IReadOnlyList<ReporteRos>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        bool? soloPendientesEnvio = null,
        int limite = 200,
        CancellationToken ct = default);

    /// <summary>Verifica si existe una sesión con quórum del órgano de cumplimiento en <c>gob_sesion</c>.</summary>
    Task<bool> ExisteSesionComiteCumplimiento(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionComiteId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la señal de alerta indicada en <c>pla_senal_alerta</c>.</summary>
    Task<bool> ExisteSenalAlerta(
        ITransaccionUnidadDeTrabajo tx,
        Guid senalId,
        CancellationToken ct = default);

    /// <summary>Obtiene una señal de alerta existente en <c>pla_senal_alerta</c> para ROS manual sin señal explícita.</summary>
    Task<Guid?> ObtenerPrimeraSenalAlerta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Lista las fechas de feriados vigentes en <c>reg_feriado</c> dentro del intervalo indicado.</summary>
    Task<IReadOnlySet<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);
}
