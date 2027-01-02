using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="SesionUsuario"/> (<c>aud_sesion_usuario</c>) y
/// consulta de solo lectura de roles y permisos.
/// </summary>
public sealed class SesionUsuarioRepositorio : ISesionUsuarioRepositorio, IRepositorioDesbloqueoSesion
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

    /// <summary>
    /// Consulta compartida de roles efectivos en la fecha operativa vigente; impide que el rol
    /// temporal de Oficial de Cumplimiento quede habilitado si la suplencia del Representante Legal
    /// ya no se encuentra <c>VIGENTE</c> (Issue #20).
    /// </summary>
    internal const string SqlRolesVigentes = """
        SELECT DISTINCT r.nombre
        FROM aud_usuario_rol ur
        JOIN aud_usuario u ON u.usuario_id = ur.usuario_id
        JOIN aud_rol r ON r.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND COALESCE(
              (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
              ur.desde
          ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
          AND (
              ur.rol_id <> '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd'
              OR NOT EXISTS (
                  SELECT 1
                  FROM aud_usuario_rol ur_rl
                  WHERE ur_rl.usuario_id = ur.usuario_id
                    AND ur_rl.rol_id = '4c87f77b-deed-55a2-ac01-f70f80e03581'
                    AND ur_rl.desde <= COALESCE(ur.hasta, '9999-12-31')
                    AND ur.desde <= COALESCE(ur_rl.hasta, '9999-12-31')
              )
              OR EXISTS (
                  SELECT 1
                  FROM aud_suplencia_rol sr
                  WHERE sr.usuario_suplente_id = ur.usuario_id
                    AND sr.rol_titular_id = '4c87f77b-deed-55a2-ac01-f70f80e03581'
                    AND sr.rol_suplido_id = ur.rol_id
                    AND sr.estado = 'VIGENTE'
                    AND COALESCE(
                        (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                        ur.desde
                    ) BETWEEN sr.desde AND sr.hasta
              )
          )
        ORDER BY r.nombre;
        """;

    private const string SqlPermisosVigentes = """
        SELECT rp.permiso AS Permiso,
               CASE WHEN MIN(rp.monto_limite) = 0 THEN 0 ELSE MAX(rp.monto_limite) END AS MontoLimite
        FROM aud_usuario_rol ur
        JOIN aud_usuario u ON u.usuario_id = ur.usuario_id
        JOIN aud_rol_permiso rp ON rp.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND COALESCE(
              (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
              ur.desde
          ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
          AND (
              ur.rol_id <> '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd'
              OR NOT EXISTS (
                  SELECT 1
                  FROM aud_usuario_rol ur_rl
                  WHERE ur_rl.usuario_id = ur.usuario_id
                    AND ur_rl.rol_id = '4c87f77b-deed-55a2-ac01-f70f80e03581'
                    AND ur_rl.desde <= COALESCE(ur.hasta, '9999-12-31')
                    AND ur.desde <= COALESCE(ur_rl.hasta, '9999-12-31')
              )
              OR EXISTS (
                  SELECT 1
                  FROM aud_suplencia_rol sr
                  WHERE sr.usuario_suplente_id = ur.usuario_id
                    AND sr.rol_titular_id = '4c87f77b-deed-55a2-ac01-f70f80e03581'
                    AND sr.rol_suplido_id = ur.rol_id
                    AND sr.estado = 'VIGENTE'
                    AND COALESCE(
                        (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                        ur.desde
                    ) BETWEEN sr.desde AND sr.hasta
              )
          )
        GROUP BY rp.permiso
        ORDER BY rp.permiso;
        """;

    private readonly ConsultaSql? _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de los manejadores de tipo SQLite.</summary>
    public SesionUsuarioRepositorio(ConsultaSql? consultas = null)
    {
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<SesionParaDesbloqueo?> ObtenerSesionAbierta(
        ITransaccionUnidadDeTrabajo transaccion, Guid sesionId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT usuario_id AS UsuarioId, inicio AS InicioUtc, ip AS Ip, dispositivo AS Dispositivo
            FROM aud_sesion_usuario
            WHERE sesion_usuario_id = @sesionId AND resultado = 'EXITO' AND fin IS NULL
            LIMIT 1;
            """;
        return await transaccion.Conexion.QuerySingleOrDefaultAsync<SesionParaDesbloqueo>(
            new CommandDefinition(sql, new { sesionId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task CerrarSesion(
        ITransaccionUnidadDeTrabajo transaccion, Guid sesionId, DateTimeOffset finUtc, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            UPDATE aud_sesion_usuario
            SET fin = @fin
            WHERE sesion_usuario_id = @sesionId AND fin IS NULL;
            """;
        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { sesionId, fin = finUtc.ToUniversalTime() }, transaccion.Transaccion, cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> CerrarSesionesAbiertasDeUsuario(
        ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, DateTimeOffset finUtc, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sqlIds = """
            SELECT CAST(sesion_usuario_id AS TEXT)
            FROM aud_sesion_usuario
            WHERE usuario_id = @usuarioId AND resultado = 'EXITO' AND fin IS NULL;
            """;
        const string sqlCerrar = """
            UPDATE aud_sesion_usuario
            SET fin = @fin
            WHERE usuario_id = @usuarioId AND resultado = 'EXITO' AND fin IS NULL;
            """;
        var textos = await transaccion.Conexion.QueryAsync<string>(
            new CommandDefinition(sqlIds, new { usuarioId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        var ids = new List<Guid>();
        foreach (var texto in textos)
        {
            if (Guid.TryParse(texto, out var id))
            {
                ids.Add(id);
            }
        }

        if (ids.Count > 0)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(sqlCerrar, new { usuarioId, fin = finUtc.ToUniversalTime() }, transaccion.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);
        }

        return ids;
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

        var filasPermisos = await ConsultaSql.ConsultarEnTransaccion<FilaPermisoLimite>(
            transaccion,
            SqlPermisosVigentes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        return ConstruirRolesYPermisos(roles, filasPermisos);
    }

    /// <inheritdoc />
    public async Task<RolesYPermisosUsuario> ObtenerRolesYPermisos(
        Guid usuarioId,
        CancellationToken ct = default)
    {
        if (_consultas is null)
        {
            throw new InvalidOperationException(
                "SesionUsuarioRepositorio requiere ConsultaSql para leer roles y permisos fuera de una transacción.");
        }

        var roles = await _consultas.Consultar<string>(
            SqlRolesVigentes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        var filasPermisos = await _consultas.Consultar<FilaPermisoLimite>(
            SqlPermisosVigentes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        return ConstruirRolesYPermisos(roles, filasPermisos);
    }

    private static RolesYPermisosUsuario ConstruirRolesYPermisos(
        IReadOnlyList<string> roles,
        IReadOnlyList<FilaPermisoLimite> filas)
    {
        var permisos = new List<string>(filas.Count);
        var limites = new Dictionary<string, long>(filas.Count, StringComparer.Ordinal);
        foreach (var fila in filas)
        {
            permisos.Add(fila.Permiso);
            limites[fila.Permiso] = fila.MontoLimite;
        }

        return new RolesYPermisosUsuario(roles, permisos, limites);
    }

    private sealed class FilaPermisoLimite
    {
        public string Permiso { get; init; } = string.Empty;
        public long MontoLimite { get; init; }
    }
}
