using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="Usuario"/> sobre <c>aud_usuario</c>
///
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

/// <summary>
/// Puerto de administración completa de <see cref="Usuario"/> y sus asignaciones en
/// <c>aud_usuario_rol</c>, segregado de <see cref="IUsuarioRepositorio"/>.
/// </summary>
public interface IUsuarioAdministracionRepositorio : IUsuarioRepositorio
{
    /// <summary>Obtiene un usuario y sus asignaciones de rol por identificador dentro de la transacción activa.</summary>
    Task<Usuario?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default);

    /// <summary>Verifica si la persona existe en <c>per_persona</c> e informa si corresponde a persona natural.</summary>
    Task<bool?> EsPersonaNatural(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo usuario en <c>aud_usuario</c> dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Usuario usuario,
        CancellationToken ct = default);

    /// <summary>Registra o reactiva una asignación en <c>aud_usuario_rol</c> cuando su período previo ya venció.</summary>
    Task GuardarAsignacionRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        AsignacionRolUsuario asignacion,
        CancellationToken ct = default);

    /// <summary>Actualiza la fecha de retiro (<c>hasta</c>) de un rol asignado al usuario.</summary>
    Task ActualizarCierreRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        Guid rolId,
        DateOnly fechaRetiro,
        CancellationToken ct = default);

    /// <summary>
    /// Actualiza explícitamente el intervalo [<paramref name="desde"/>, <paramref name="hasta"/>] de
    /// un rol en <c>aud_usuario_rol</c> (p. ej. invalidación de asignación futura al cerrar suplencia).
    /// </summary>
    Task ActualizarVigenciaRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        Guid rolId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    /// <summary>
    /// Verifica en solo lectura si el actor posee un rol o permiso administrativo vigente sin
    /// adquirir bloqueo de escritura (evita deriva KDF o contención previa a autorización).
    /// </summary>
    Task<bool> EsAdministradorVigente(
        Guid usuarioId,
        CancellationToken ct = default);

    /// <summary>Indica en solo lectura si ya existe al menos un usuario humano (distinto de <c>sistema</c>).</summary>
    Task<bool> ExistenUsuariosHumanos(CancellationToken ct = default);

    /// <summary>Indica dentro de una transacción activa si ya existe al menos un usuario humano.</summary>
    Task<bool> ExistenUsuariosHumanos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);
}
