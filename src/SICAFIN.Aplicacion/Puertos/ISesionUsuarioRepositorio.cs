using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>Roles y permisos vigentes consultados en solo lectura para armar el menú del usuario (SCRUM-31).</summary>
public sealed record RolesYPermisosUsuario(
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permisos);

/// <summary>
/// Puerto de persistencia de <see cref="SesionUsuario"/> en <c>aud_sesion_usuario</c> y lectura de
/// roles y permisos asignados (SCRUM-31, ADR-035).
/// </summary>
public interface ISesionUsuarioRepositorio
{
    /// <summary>Inserta una fila de sesión exitosa, intento fallido o bloqueo dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SesionUsuario sesion,
        CancellationToken ct = default);

    /// <summary>Cuenta los intentos fallidos consecutivos posteriores al último evento <c>EXITO</c> o <c>BLOQUEO</c>.</summary>
    Task<int> ContarIntentosFallidosRecientes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default);

    /// <summary>Lee los roles vigentes y los permisos efectivos de <c>aud_usuario_rol</c>, <c>aud_rol</c> y <c>aud_rol_permiso</c>.</summary>
    Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default);

    /// <summary>Lee los roles y permisos vigentes en solo lectura sin abrir transacción <c>BEGIN IMMEDIATE</c>.</summary>
    Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(
        Guid usuarioId,
        CancellationToken ct = default);
}
