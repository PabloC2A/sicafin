using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="Rol"/> sobre <c>aud_rol</c>,
/// <c>aud_rol_permiso</c> y <c>aud_incompatibilidad_rol</c> (SCRUM-32, ADR-035).
/// </summary>
public interface IRolRepositorio
{
    /// <summary>Obtiene un rol por identificador con sus permisos e incompatibilidades.</summary>
    Task<Rol?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid rolId,
        CancellationToken ct = default);

    /// <summary>Obtiene un rol por su nombre único.</summary>
    Task<Rol?> ObtenerPorNombre(
        ITransaccionUnidadDeTrabajo transaccion,
        string nombre,
        CancellationToken ct = default);

    /// <summary>
    /// Consulta el conjunto simétrico de roles incompatibles declarados en
    /// <c>aud_incompatibilidad_rol</c> para <paramref name="rolId"/>.
    /// </summary>
    Task<IReadOnlySet<Guid>> ObtenerIncompatibles(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid rolId,
        CancellationToken ct = default);

    /// <summary>Inserta el rol nuevo junto con sus permisos e incompatibilidades en la transacción.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Rol rol,
        CancellationToken ct = default);
}
