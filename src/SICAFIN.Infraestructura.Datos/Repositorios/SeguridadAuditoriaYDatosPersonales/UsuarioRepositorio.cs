using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para la raíz de agregado <see cref="Usuario"/>
/// (<c>aud_usuario</c>; SCRUM-31, ADR-035).
/// </summary>
public sealed class UsuarioRepositorio : IUsuarioRepositorio
{
    private const string SqlObtenerPorNombreUsuario = """
        SELECT u.usuario_id AS UsuarioId,
               u.persona_id AS PersonaId,
               u.nombre_usuario AS NombreUsuario,
               u.hash_clave AS HashClave,
               u.segundo_factor_activo AS SegundoFactorActivo,
               u.estado AS EstadoTexto,
               u.fecha_alta AS FechaAlta,
               u.fecha_baja AS FechaBajaTexto,
               CASE WHEN p.tipo_persona = 'N' THEN 1 ELSE 0 END AS EsPersonaNatural
        FROM aud_usuario u
        JOIN per_persona p ON p.persona_id = u.persona_id
        WHERE u.nombre_usuario = @nombreUsuario
        LIMIT 1;
        """;

    private const string SqlActualizarEstado = """
        UPDATE aud_usuario
        SET estado = @estado
        WHERE usuario_id = @usuarioId;
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de los manejadores de tipo SQLite.</summary>
    public UsuarioRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<Usuario?> ObtenerPorNombreUsuario(
        string nombreUsuario,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreUsuario);

        var fila = await _consultas.ConsultarUno<FilaUsuario>(
            SqlObtenerPorNombreUsuario,
            new { nombreUsuario = nombreUsuario.Trim() },
            ct).ConfigureAwait(false);

        return MapearUsuario(fila);
    }

    /// <inheritdoc />
    public async Task<Usuario?> ObtenerPorNombreUsuario(
        ITransaccionUnidadDeTrabajo transaccion,
        string nombreUsuario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreUsuario);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaUsuario>(
            transaccion,
            SqlObtenerPorNombreUsuario,
            new { nombreUsuario = nombreUsuario.Trim() },
            ct).ConfigureAwait(false);

        return MapearUsuario(fila);
    }

    private static Usuario? MapearUsuario(FilaUsuario? fila)
    {
        if (fila is null)
        {
            return null;
        }

        DateOnly? fechaBaja = string.IsNullOrWhiteSpace(fila.FechaBajaTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaBajaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return new Usuario(
            fila.UsuarioId,
            fila.PersonaId,
            fila.NombreUsuario,
            fila.HashClave,
            fila.SegundoFactorActivo != 0,
            Usuario.ParsearEstado(fila.EstadoTexto),
            fila.FechaAlta,
            fechaBaja,
            fila.EsPersonaNatural != 0);
    }

    /// <inheritdoc />
    public Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Usuario usuario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(usuario);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstado,
                new { usuarioId = usuario.UsuarioId, estado = usuario.EstadoComoTexto() },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed record FilaUsuario(
        Guid UsuarioId,
        Guid PersonaId,
        string NombreUsuario,
        string HashClave,
        long SegundoFactorActivo,
        string EstadoTexto,
        DateOnly FechaAlta,
        string? FechaBajaTexto,
        long EsPersonaNatural);
}
