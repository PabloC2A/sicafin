using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="Usuario"/> sobre <c>aud_usuario</c>
/// (SCRUM-31, ADR-035).
/// </summary>
public interface IUsuarioRepositorio
{
    /// <summary>Consulta en solo lectura por <c>nombre_usuario</c> sin retener bloqueo de escritura.</summary>
    Task<Usuario?> ObtenerPorNombreUsuario(
        string nombreUsuario,
        CancellationToken ct = default);

    /// <summary>Obtiene un usuario por su <c>nombre_usuario</c> dentro de una transacción activa.</summary>
    Task<Usuario?> ObtenerPorNombreUsuario(
        ITransaccionUnidadDeTrabajo transaccion,
        string nombreUsuario,
        CancellationToken ct = default);

    /// <summary>Persiste el estado vigente (<c>ACTIVO</c>, <c>BLOQUEADO</c>, <c>BAJA</c>) del usuario.</summary>
    Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Usuario usuario,
        CancellationToken ct = default);
}
