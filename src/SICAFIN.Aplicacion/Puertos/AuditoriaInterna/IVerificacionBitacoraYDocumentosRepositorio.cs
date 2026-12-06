using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.Puertos.AuditoriaInterna;

/// <summary>
/// Puerto de lectura transaccional para verificar la cadena SHA-256 de la bitácora,
/// los sellos registrados y la muestra de documentos digitales (<c>SCRUM-118 / CU-D14.4</c>, <c>ADR-035</c>).
/// </summary>
public interface IVerificacionBitacoraYDocumentosRepositorio
{
    /// <summary>
    /// Obtiene la huella <c>hash_actual</c> del evento inmediatamente anterior a
    /// <paramref name="primerEventoId"/>, o <c>null</c> si no existe predecesor.
    /// </summary>
    Task<string?> ObtenerHashAnteriorBase(
        ITransaccionUnidadDeTrabajo transaccion,
        long primerEventoId,
        CancellationToken ct = default);

    /// <summary>
    /// Lista en orden ascendente de <c>evento_id</c> los eventos de <c>aud_bitacora_auditoria</c>
    /// dentro del rango opcional indicado, preservando el literal exacto de <c>fecha_hora_utc</c>.
    /// </summary>
    Task<IReadOnlyList<EventoBitacoraVerificable>> ListarEventosCadena(
        ITransaccionUnidadDeTrabajo transaccion,
        long? eventoDesde = null,
        long? eventoHasta = null,
        CancellationToken ct = default);

    /// <summary>Lista en orden ascendente los <c>evento_id</c> reportados por <c>v_aud_cadena_rota</c>.</summary>
    Task<IReadOnlyList<long>> ListarEventosEnVistaCadenaRota(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Lista los sellos de <c>aud_sello_bitacora</c> aplicables al rango indicado.</summary>
    Task<IReadOnlyList<SelloBitacora>> ListarSellos(
        ITransaccionUnidadDeTrabajo transaccion,
        long? eventoDesde = null,
        long? eventoHasta = null,
        CancellationToken ct = default);

    /// <summary>Obtiene los metadatos registrados en <c>cmp_archivo_digital</c> para la lista indicada.</summary>
    Task<IReadOnlyList<ArchivoDigital>> ListarArchivosPorIds(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<Guid> archivoIds,
        CancellationToken ct = default);

    /// <summary>Obtiene una muestra determinista de documentos digitales registrados en <c>cmp_archivo_digital</c>.</summary>
    Task<IReadOnlyList<ArchivoDigital>> ListarMuestraArchivos(
        ITransaccionUnidadDeTrabajo transaccion,
        int limite,
        CancellationToken ct = default);
}
