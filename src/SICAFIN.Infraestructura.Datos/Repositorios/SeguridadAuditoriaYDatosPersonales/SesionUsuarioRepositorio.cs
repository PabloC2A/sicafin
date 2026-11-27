using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="SesionUsuario"/> (<c>aud_sesion_usuario</c>) y
/// consulta de solo lectura de roles y permisos (SCRUM-31, ADR-035).
/// </summary>
public sealed class SesionUsuarioRepositorio : ISesionUsuarioRepositorio
{
    private const string SqlInsertarSesion = """
        INSERT INTO aud_sesion_usuario (
            sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
        ) VALUES (
            @sesionUsuarioId, @usuarioId, @inicioUtc, @finUtc, @ip, @dispositivo, @resultado, @huellaToken
        );
        """;

    private const string SqlContarIntentosFallidosRecientes = """
        SELECT COUNT(*)
        FROM aud_sesion_usuario
        WHERE usuario_id = @usuarioId
          AND resultado = 'FALLO'
          AND rowid > COALESCE(
              (SELECT MAX(rowid)
               FROM aud_sesion_usuario
               WHERE usuario_id = @usuarioId
                 AND resultado IN ('EXITO', 'BLOQUEO')),
              0);
        """;

    private const string SqlRolesVigentes = """
        SELECT DISTINCT r.nombre
        FROM aud_usuario_rol ur
        JOIN aud_rol r ON r.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND COALESCE(
              (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
              ur.desde
          ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
        ORDER BY r.nombre;
        """;

    private const string SqlPermisosVigentes = """
        SELECT DISTINCT rp.permiso
        FROM aud_usuario_rol ur
        JOIN aud_rol_permiso rp ON rp.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND COALESCE(
              (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
              ur.desde
          ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
        ORDER BY rp.permiso;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de los manejadores de tipo SQLite.</summary>
    public SesionUsuarioRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SesionUsuario sesion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(sesion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSesion,
                new
                {
                    sesionUsuarioId = sesion.SesionUsuarioId,
                    usuarioId = sesion.UsuarioId,
                    inicioUtc = sesion.InicioUtc,
                    finUtc = sesion.FinUtc,
                    ip = sesion.Ip,
                    dispositivo = sesion.Dispositivo,
                    resultado = sesion.ResultadoComoTexto(),
                    huellaToken = sesion.HuellaToken,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<int> ContarIntentosFallidosRecientes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var total = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlContarIntentosFallidosRecientes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        return checked((int)total);
    }

    /// <inheritdoc />
    public async Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var roles = await ConsultaSql.ConsultarEnTransaccion<string>(
            transaccion,
            SqlRolesVigentes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        var permisos = await ConsultaSql.ConsultarEnTransaccion<string>(
            transaccion,
            SqlPermisosVigentes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        return new RolesYPermisosUsuario(roles, permisos);
    }
}
