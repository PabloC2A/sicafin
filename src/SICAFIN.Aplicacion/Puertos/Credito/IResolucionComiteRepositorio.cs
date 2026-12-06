using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>Información básica de un órgano institucional competente (<c>gob_organo</c>; <c>SCRUM-70</c>).</summary>
public sealed record DatosOrganoComite(
    Guid OrganoId,
    string TipoOrgano,
    bool EsUnipersonal);

/// <summary>Datos vigentes de un dignatario votante del órgano competente (<c>gob_dignatario</c>; <c>SCRUM-70</c>).</summary>
public sealed record DatosDignatarioComite(
    Guid DignatarioId,
    Guid OrganoId,
    Guid SocioId,
    Guid PersonaId,
    string Cargo,
    bool Vigente);

/// <summary>
/// Puerto de persistencia y consulta para resoluciones de comité de crédito, votos individuales y
/// excepciones justificadas (<c>gob_resolucion_organo</c>, <c>cre_aprobacion_credito</c>,
/// <c>cre_excepcion_credito</c>, <c>gob_dignatario</c>, <c>gob_organo</c>; <c>SCRUM-70</c>, <c>ADR-035</c>).
/// </summary>
public interface IResolucionComiteRepositorio
{
    /// <summary>Obtiene los datos del órgano indicado, o <c>null</c> si no existe.</summary>
    Task<DatosOrganoComite?> ObtenerDatosOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default);

    /// <summary>Obtiene los dignatarios solicitados junto con su vigencia a la fecha operativa.</summary>
    Task<IReadOnlyDictionary<Guid, DatosDignatarioComite>> ObtenerDignatariosPorIds(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyCollection<Guid> dignatarioIds,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Inserta la resolución de sesión en <c>gob_resolucion_organo</c>.</summary>
    Task InsertarResolucionOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        ResolucionOrgano resolucion,
        CancellationToken ct = default);

    /// <summary>Inserta un voto individual del comité en <c>cre_aprobacion_credito</c>.</summary>
    Task InsertarAprobacionCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        AprobacionCredito aprobacion,
        CancellationToken ct = default);

    /// <summary>Inserta una excepción justificada de política en <c>cre_excepcion_credito</c>.</summary>
    Task InsertarExcepcionCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        ExcepcionCredito excepcion,
        CancellationToken ct = default);

    /// <summary>Lista los votos registrados para una solicitud de crédito.</summary>
    Task<IReadOnlyList<AprobacionCredito>> ListarAprobacionesPorSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);

    /// <summary>Obtiene la excepción registrada para una solicitud de crédito, o <c>null</c> si no existe.</summary>
    Task<ExcepcionCredito?> ObtenerExcepcionPorSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);
}
