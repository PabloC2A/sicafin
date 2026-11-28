using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;

/// <summary>
/// Puerto de lectura y carga de agregado para la raíz <see cref="Persona"/>
/// (<c>per_persona</c>; SCRUM-40, ADR-035).
/// </summary>
public interface IPersonaRepositorio
{
    /// <summary>Obtiene una persona con su historial vigente de consentimientos dentro de la transacción.</summary>
    Task<Persona?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);
}
