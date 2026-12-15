namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>
/// Proyección mínima de una sesión humana activa consultada para validar un token opaco
///
/// </summary>
/// <param name="SesionId">Identificador de la sesión en <c>aud_sesion_usuario</c>.</param>
/// <param name="UsuarioId">Identificador del usuario activo propietario de la sesión.</param>
/// <param name="NombreUsuario">Nombre de usuario asociado para establecer el ámbito de sesión.</param>
/// <param name="HuellaToken">Resumen SHA-256 hexadecimal almacenado en <c>aud_sesion_usuario.huella_token</c>.</param>
/// <param name="Roles">Roles efectivos vigentes del usuario en la fecha operativa actual.</param>
/// <param name="InicioUtc">Instante UTC de creación de la sesión en <c>aud_sesion_usuario.inicio</c> para expiración absoluta (ASVS 7.3.2).</param>
public sealed record SesionActivaParaValidacion(
    Guid SesionId,
    Guid UsuarioId,
    string NombreUsuario,
    string? HuellaToken,
    IReadOnlyList<string> Roles,
    DateTimeOffset? InicioUtc = null);

/// <summary>
/// Resultado técnico del intento de cierre de una sesión vencida en <c>aud_sesion_usuario</c>
///
/// </summary>
/// <param name="Exito">Indica si el cierre se confirmó correctamente en la base de datos.</param>
/// <param name="CodigoMotor">Código de error SQLite cuando la operación falla en el motor.</param>
public sealed record ResultadoCierreSesion(
    bool Exito,
    int? CodigoMotor = null);

/// <summary>
/// Puerto de persistencia para validar tokens de sesión y cerrar sesiones vencidas por
/// inactividad fuera de una unidad de trabajo de negocio.
/// </summary>
public interface IRepositorioValidacionSesion
{
    /// <summary>
    /// Consulta una sesión humana activa y abierta (<c>fin IS NULL</c>) por la huella SHA-256 del
    /// token opaco, excluyendo la cuenta técnica <c>sistema</c>, junto con sus roles vigentes.
    /// </summary>
    Task<SesionActivaParaValidacion?> ObtenerSesionActivaPorHuella(
        string huellaToken,
        CancellationToken ct = default);

    /// <summary>
    /// Registra la fecha y hora UTC de cierre (<c>fin</c>) de una sesión vencida dentro de una
    /// transacción inmediata <c>BEGIN IMMEDIATE</c>.
    /// </summary>
    Task<ResultadoCierreSesion> CerrarSesionPorVencimiento(
        Guid sesionId,
        DateTimeOffset finUtc,
        CancellationToken ct = default);
}
