using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;

/// <summary>
/// Puerto de persistencia para los consentimientos LOPDP de una persona
/// (<c>per_consentimiento_datos</c>; SCRUM-40, ADR-035).
/// </summary>
public interface IConsentimientoDatosRepositorio
{
    /// <summary>Lista en orden cronológico los consentimientos y revocatorias registrados para la persona.</summary>
    Task<IReadOnlyList<ConsentimientoDatos>> ListarPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene un registro específico de consentimiento o revocatoria por su identificador.</summary>
    Task<ConsentimientoDatos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid consentimientoId,
        CancellationToken ct = default);

    /// <summary>Inserta un registro inmutable de otorgamiento o revocatoria dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ConsentimientoDatos consentimiento,
        CancellationToken ct = default);
}
