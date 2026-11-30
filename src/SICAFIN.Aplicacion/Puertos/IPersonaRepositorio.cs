using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;

/// <summary>
/// Puerto de lectura y escritura de agregado para la raíz <see cref="Persona"/>
/// (<c>per_persona</c>, <c>per_persona_direccion</c>, <c>per_persona_contacto</c>,
/// <c>per_persona_relacion</c>; SCRUM-39, SCRUM-40, ADR-035).
/// </summary>
public interface IPersonaRepositorio
{
    /// <summary>Obtiene una persona con direcciones, contactos, relaciones y consentimientos dentro de la transacción.</summary>
    Task<Persona?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene una persona por su número de identificación único (<c>per_persona.identificacion</c>).</summary>
    Task<Persona?> ObtenerPorIdentificacion(
        ITransaccionUnidadDeTrabajo transaccion,
        string identificacion,
        CancellationToken ct = default);

    /// <summary>Verifica si la parroquia indicada existe en <c>reg_parroquia</c>.</summary>
    Task<bool> ParroquiaExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default);

    /// <summary>Obtiene el grado máximo permitido para el tipo de relación o <c>null</c> si no existe en <c>per_tipo_relacion</c>.</summary>
    Task<int?> ObtenerGradoMaximoTipoRelacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoRelacionId,
        CancellationToken ct = default);

    /// <summary>Persiste la persona junto con sus direcciones, contactos y relaciones iniciales.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Persona persona,
        CancellationToken ct = default);

    /// <summary>Agrega nuevos medios de contacto a una persona ya registrada.</summary>
    Task InsertarContactos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ContactoPersona> contactos,
        CancellationToken ct = default);

    /// <summary>Actualiza medios de contacto existentes pertenecientes a la persona.</summary>
    Task ActualizarContactos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ContactoPersona> contactos,
        CancellationToken ct = default);
}
