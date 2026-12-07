using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Puerto transaccional de persistencia para incidentes de seguridad y sus evidencias
/// (<c>aud_incidente_seguridad</c>, <c>aud_evidencia_incidente</c>; <c>CU-D13.8</c>, <c>SCRUM-111</c>, <c>ADR-035</c>).
/// </summary>
public interface IIncidenteSeguridadRepositorio
{
    /// <summary>Obtiene un incidente de seguridad por su identificador.</summary>
    Task<IncidenteSeguridad?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid incidenteId,
        CancellationToken ct = default);

    /// <summary>Lista incidentes de seguridad registrados, opcionalmente filtrados por afectación de datos personales.</summary>
    Task<IReadOnlyList<IncidenteSeguridad>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        bool? soloDatosPersonales = null,
        CancellationToken ct = default);

    /// <summary>Lista los identificadores de archivo digital asociados como evidencia del incidente.</summary>
    Task<IReadOnlyList<Guid>> ListarEvidenciasArchivoId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid incidenteId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe un archivo digital en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ArchivoDigitalExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo incidente en <c>aud_incidente_seguridad</c> y sus evidencias opcionales.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        IncidenteSeguridad incidente,
        IReadOnlyList<Guid>? archivoEvidenciaIds = null,
        CancellationToken ct = default);

    /// <summary>
    /// Actualiza únicamente los campos mutables de gestión (conocimiento, notificaciones, excepción de riesgo y medidas),
    /// respetando el disparador de inmutabilidad sobre la cabecera del incidente.
    /// </summary>
    Task ActualizarGestion(
        ITransaccionUnidadDeTrabajo transaccion,
        IncidenteSeguridad incidente,
        IReadOnlyList<Guid>? nuevosArchivoEvidenciaIds = null,
        CancellationToken ct = default);

    /// <summary>Lista los feriados vigentes en <c>reg_feriado</c> dentro del intervalo indicado.</summary>
    Task<IReadOnlyList<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);
}
