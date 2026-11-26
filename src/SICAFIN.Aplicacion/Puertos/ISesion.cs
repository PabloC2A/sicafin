namespace SICAFIN.Aplicacion.Puertos;

/// <summary>
/// Sesión autenticada del operador que invoca el servicio y conmutación controlada hacia la sesión
/// técnica interna <c>sistema</c> (U-01 CA-6, ADR-032).
/// </summary>
public interface ISesion
{
    /// <summary>Identificador del usuario autenticado, o <c>null</c> si no hay sesión.</summary>
    Guid? UsuarioId { get; }

    /// <summary>Nombre de usuario autenticado, o <c>null</c> si no hay sesión.</summary>
    string? NombreUsuario { get; }

    /// <summary>Identificador de la fila en <c>aud_sesion_usuario</c> que recibe <c>ctx_sesion()</c>.</summary>
    Guid? SesionId { get; }

    /// <summary>Roles vigentes asignados al usuario en la sesión activa.</summary>
    IReadOnlyList<string> Roles { get; }

    /// <summary>Indica si existe una sesión autenticada vigente.</summary>
    bool Autenticada { get; }

    /// <summary>Indica si la ejecución actual corre bajo el ámbito interno de <c>sistema</c>.</summary>
    bool EsSistema { get; }

    /// <summary>
    /// Conmuta <c>ctx_sesion()</c> a la sesión técnica interna de <c>sistema</c> y restablece
    /// incondicionalmente la sesión previa al salir del bloque (<c>Dispose</c>).
    /// Permanecen en <see cref="ISesion"/> por especificación explícita de <c>U-01</c> para que
    /// los servicios de aplicación (por ejemplo <c>SCRUM-83</c>) ejecuten asientos automáticos
    /// internos mientras <c>ValidadorSesion</c> bloquea su uso por red.
    /// </summary>
    IDisposable AmbitoSistema();
}
