using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Servicio.Sesion;

/// <summary>
/// Contexto de sesión por flujo asíncrono (<see cref="AsyncLocal{T}"/>) con restablecimiento
/// determinista y conmutación controlada hacia la sesión técnica <c>sistema</c> (U-01 CA-6).
/// </summary>
public sealed class SesionActual : ISesion
{
    /// <summary>Nombre oficial del encabezado gRPC portador del token opaco.</summary>
    public const string EncabezadoSesion = "sicafin-sesion";

    /// <summary>Sesión técnica interna sembrada para el usuario <c>sistema</c> (nunca utilizable por gRPC).</summary>
    public static readonly Guid SesionTecnicaSistemaId = Guid.Parse("01920000-0000-7000-8000-000000000001");

    /// <summary>Identificador del usuario técnico interno <c>sistema</c>.</summary>
    public static readonly Guid UsuarioSistemaId = Guid.Parse("4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1");

    private static readonly AsyncLocal<EstadoSesion?> Contexto = new();

    /// <inheritdoc />
    public Guid? UsuarioId => Contexto.Value?.UsuarioId;

    /// <inheritdoc />
    public string? NombreUsuario => Contexto.Value?.NombreUsuario;

    /// <inheritdoc />
    public Guid? SesionId => Contexto.Value?.SesionId;

    /// <inheritdoc />
    public IReadOnlyList<string> Roles => Contexto.Value?.Roles ?? [];

    /// <inheritdoc />
    public bool Autenticada => Contexto.Value is not null;

    /// <inheritdoc />
    public bool EsSistema => Contexto.Value?.EsSistema ?? false;

    /// <summary>
    /// Proveedor entregado a <c>FabricaConexiones</c> para resolver <c>ctx_sesion()</c> en cada SQL.
    /// </summary>
    public static Guid? ObtenerSesionSql() => Contexto.Value?.SesionId;

    /// <summary>
    /// Establece la sesión humana resuelta y devuelve un ámbito que restablece el estado previo en
    /// <see cref="IDisposable.Dispose"/>.
    /// </summary>
    public static IDisposable Establecer(
        Guid usuarioId,
        string nombreUsuario,
        Guid sesionId,
        IReadOnlyList<string> roles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreUsuario);
        ArgumentNullException.ThrowIfNull(roles);
        return CambiarEstado(new EstadoSesion(usuarioId, nombreUsuario, sesionId, roles, EsSistema: false));
    }

    /// <summary>Limpia el contexto actual y restablece el previo al salir (uso exclusivo de pruebas o llamadas anónimas).</summary>
    internal static IDisposable SinSesion() => CambiarEstado(null);

    /// <inheritdoc />
    public IDisposable AmbitoSistema() =>
        CambiarEstado(new EstadoSesion(UsuarioSistemaId, "sistema", SesionTecnicaSistemaId, ["SISTEMA"], EsSistema: true));

    /// <summary>Genera un token opaco criptográfico aleatorio de 256 bits independiente de <c>sesion_usuario_id</c>.</summary>
    public static string GenerarTokenOpaco()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Calcula el resumen SHA-256 en hexadecimal minúsculo almacenado en <c>huella_token</c>.</summary>
    public static string CalcularHuellaToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private static AmbitoRestauracion CambiarEstado(EstadoSesion? nuevo)
    {
        var previo = Contexto.Value;
        Contexto.Value = nuevo;
        return new AmbitoRestauracion(previo);
    }

    private sealed record EstadoSesion(
        Guid UsuarioId,
        string NombreUsuario,
        Guid SesionId,
        IReadOnlyList<string> Roles,
        bool EsSistema);

    private sealed class AmbitoRestauracion : IDisposable
    {
        private readonly EstadoSesion? _previo;
        private bool _liberado;

        public AmbitoRestauracion(EstadoSesion? previo)
        {
            _previo = previo;
        }

        public void Dispose()
        {
            if (_liberado)
            {
                return;
            }

            Contexto.Value = _previo;
            _liberado = true;
        }
    }
}
