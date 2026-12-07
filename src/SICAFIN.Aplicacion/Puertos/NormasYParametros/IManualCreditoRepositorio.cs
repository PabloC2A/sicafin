using SICAFIN.Dominio.OriginacionDeCredito;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para el agregado <see cref="ManualCredito"/> (<c>pla_manual_interno</c> y
/// <c>pla_version_manual</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>, <c>ADR-035</c>).
/// </summary>
public interface IManualCreditoRepositorio
{
    /// <summary>Obtiene el manual interno de crédito con todas sus versiones y niveles, o <c>null</c>.</summary>
    Task<ManualCredito?> ObtenerManualCredito(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Inserta el registro raíz del manual interno de crédito en <c>pla_manual_interno</c>.</summary>
    Task InsertarManual(
        ITransaccionUnidadDeTrabajo tx,
        ManualCredito manual,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva versión inmutable en <c>pla_version_manual</c>.</summary>
    Task InsertarVersion(
        ITransaccionUnidadDeTrabajo tx,
        VersionManualCredito version,
        CancellationToken ct = default);

    /// <summary>
    /// Verifica que la resolución exista y corresponda a un órgano directivo competente con cuórum,
    /// sesión no informativa, mayoría válida y materia de crédito o reglamento.
    /// </summary>
    Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Verifica que todos los órganos referenciados por los niveles de aprobación existan.</summary>
    Task<bool> ExistenOrganos(
        ITransaccionUnidadDeTrabajo tx,
        IEnumerable<Guid> organoIds,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa abierta actual, o <c>null</c> si no hay jornada abierta.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de una política de retención digital válida para archivar manuales.</summary>
    Task<Guid?> ObtenerPoliticaRetencionDigital(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);
}
