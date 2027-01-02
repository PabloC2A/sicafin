using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

/// <summary>
/// Repositorio SQL directo con Dapper para la raíz de agregado <see cref="Usuario"/>
/// (<c>aud_usuario</c>, <c>aud_usuario_rol</c>).
/// </summary>
public sealed class UsuarioRepositorio : IUsuarioAdministracionRepositorio, IUsuarioAccesoRepositorio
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

    private const string SqlObtenerPorId = """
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
        WHERE u.usuario_id = @usuarioId
        LIMIT 1;
        """;

    private const string SqlListarRolesUsuario = """
        SELECT rol_id AS RolId,
               desde AS Desde,
               hasta AS HastaTexto,
               asignado_por AS AsignadoPor
        FROM aud_usuario_rol
        WHERE usuario_id = @usuarioId
        ORDER BY desde, rol_id;
        """;

    private const string SqlEsPersonaNatural = """
        SELECT CASE WHEN tipo_persona = 'N' THEN 1 ELSE 0 END
        FROM per_persona
        WHERE persona_id = @personaId
        LIMIT 1;
        """;

    private const string SqlInsertarUsuario = """
        INSERT INTO aud_usuario (
            usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta, fecha_baja
        ) VALUES (
            @usuarioId, @personaId, @nombreUsuario, @hashClave, @segundoFactorActivo, @estado, @fechaAlta, @fechaBaja
        );
        """;

    private const string SqlExisteRolUsuario = """
        SELECT COUNT(*)
        FROM aud_usuario_rol
        WHERE usuario_id = @usuarioId
          AND rol_id = @rolId;
        """;

    private const string SqlInsertarRolUsuario = """
        INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
        VALUES (@usuarioId, @rolId, @desde, @hasta, @asignadoPor);
        """;

    private const string SqlActualizarRolUsuario = """
        UPDATE aud_usuario_rol
        SET desde = @desde,
            hasta = @hasta,
            asignado_por = @asignadoPor
        WHERE usuario_id = @usuarioId
          AND rol_id = @rolId;
        """;

    private const string SqlActualizarCierreRol = """
        UPDATE aud_usuario_rol
        SET hasta = @fechaRetiro
        WHERE usuario_id = @usuarioId
          AND rol_id = @rolId;
        """;

    private const string SqlActualizarVigenciaRol = """
        UPDATE aud_usuario_rol
        SET desde = @desde,
            hasta = @hasta
        WHERE usuario_id = @usuarioId
          AND rol_id = @rolId;
        """;

    private const string SqlActualizarEstado = """
        UPDATE aud_usuario
        SET estado = @estado
        WHERE usuario_id = @usuarioId;
        """;

    private const string SqlActualizarEstadoYFechaBaja = """
        UPDATE aud_usuario
        SET estado = @estado,
            fecha_baja = @fechaBaja
        WHERE usuario_id = @usuarioId;
        """;

    private const string SqlObtenerFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlUsuarioActivo = """
        SELECT COUNT(*)
        FROM aud_usuario
        WHERE usuario_id = @usuarioId
          AND estado = 'ACTIVO'
          AND fecha_baja IS NULL;
        """;

    private const string SqlRolesVigentesActorEnFecha = """
        SELECT DISTINCT r.nombre
        FROM aud_usuario_rol ur
        JOIN aud_usuario u ON u.usuario_id = ur.usuario_id
        JOIN aud_rol r ON r.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND @fechaOperativa BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31');
        """;

    private const string SqlPermisosVigentesActorEnFecha = """
        SELECT DISTINCT rp.permiso
        FROM aud_usuario_rol ur
        JOIN aud_usuario u ON u.usuario_id = ur.usuario_id
        JOIN aud_rol_permiso rp ON rp.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND @fechaOperativa BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31');
        """;

    private const string SqlTieneRolVigenteEnFecha = """
        SELECT COUNT(*)
        FROM aud_usuario_rol ur
        JOIN aud_usuario u ON u.usuario_id = ur.usuario_id
        JOIN aud_rol r ON r.rol_id = ur.rol_id
        WHERE ur.usuario_id = @usuarioId
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND r.nombre = @nombreRol
          AND @fechaOperativa BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31');
        """;

    private const string SqlContarOtrosAdministradoresActivos = """
        SELECT COUNT(DISTINCT u.usuario_id)
        FROM aud_usuario u
        JOIN aud_usuario_rol ur ON ur.usuario_id = u.usuario_id
        JOIN aud_rol r ON r.rol_id = ur.rol_id
        WHERE u.usuario_id <> @excluirUsuarioId
          AND u.usuario_id <> @usuarioSistemaId
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND r.nombre = @nombreRolAdmin
          AND @fechaOperativa BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31');
        """;

    private const string SqlCerrarSuplenciasVigentes = """
        UPDATE aud_suplencia_rol
        SET estado = 'REVOCADA',
            cerrado_por = @cerradoPor,
            fecha_cierre = CASE WHEN desde > @fechaCierre THEN desde ELSE @fechaCierre END
        WHERE usuario_suplente_id = @usuarioId
          AND estado = 'VIGENTE';
        """;

    private const string SqlCerrarSesionesActivas = """
        UPDATE aud_sesion_usuario
        SET fin = @finUtc
        WHERE usuario_id = @usuarioId
          AND fin IS NULL
          AND resultado = 'EXITO'
          AND sesion_usuario_id <> @sesionSistemaId;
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

    private const string SqlEsAdministradorVigente = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aud_usuario_rol ur
            JOIN aud_rol r ON r.rol_id = ur.rol_id
            WHERE ur.usuario_id = @usuarioId
              AND r.nombre = @rolAdmin
              AND COALESCE(
                  (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                  ur.desde
              ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
        ) OR (
            EXISTS (
                SELECT 1
                FROM aud_usuario_rol ur
                JOIN aud_rol_permiso rp ON rp.rol_id = ur.rol_id
                WHERE ur.usuario_id = @usuarioId
                  AND rp.permiso = @permisoAdmin
                  AND COALESCE(
                      (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                      ur.desde
                  ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
            )
            AND NOT EXISTS (
                SELECT 1
                FROM aud_usuario_rol ur
                JOIN aud_rol r ON r.rol_id = ur.rol_id
                WHERE ur.usuario_id = @usuarioId
                  AND r.nombre = @rolAuditor
                  AND COALESCE(
                      (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                      ur.desde
                  ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
            )
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlContarUsuariosHumanos = """
        SELECT COUNT(*)
        FROM aud_usuario
        WHERE usuario_id <> @usuarioSistemaId;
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
    public async Task<bool> EsUsuarioActivoAsync(Guid usuarioId, CancellationToken ct = default)
    {
        if (usuarioId == Guid.Empty)
        {
            return false;
        }

        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM aud_usuario
                WHERE usuario_id = @usuarioId
                  AND estado = 'ACTIVO'
                  AND fecha_baja IS NULL
            ) THEN 1 ELSE 0 END;
            """;
        var activo = await _consultas.ConsultarEscalar<long>(
            sql,
            new { usuarioId },
            ct).ConfigureAwait(false);
        return activo == 1;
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

    /// <inheritdoc cref="IUsuarioRepositorio.ObtenerPorId" />
    public async Task<Usuario?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaUsuario>(
            transaccion,
            SqlObtenerPorId,
            new { usuarioId },
            ct).ConfigureAwait(false);

        var usuario = MapearUsuario(fila);
        if (usuario is null)
        {
            return null;
        }

        var roles = await ConsultaSql.ConsultarEnTransaccion<FilaUsuarioRol>(
            transaccion,
            SqlListarRolesUsuario,
            new { usuarioId },
            ct).ConfigureAwait(false);

        usuario.CargarAsignaciones(roles.Select(r => new AsignacionRolUsuario(
            r.RolId,
            r.Desde,
            string.IsNullOrWhiteSpace(r.HastaTexto)
                ? null
                : DateOnly.ParseExact(r.HastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            r.AsignadoPor)));

        return usuario;
    }

    /// <inheritdoc />
    public async Task<bool?> EsPersonaNatural(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            transaccion,
            SqlEsPersonaNatural,
            new { personaId },
            ct).ConfigureAwait(false);

        return fila is null ? null : fila.Value != 0;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Usuario usuario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(usuario);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarUsuario,
                new
                {
                    usuarioId = usuario.UsuarioId,
                    personaId = usuario.PersonaId,
                    nombreUsuario = usuario.NombreUsuario,
                    hashClave = usuario.HashClave,
                    segundoFactorActivo = usuario.SegundoFactorActivo ? 1L : 0L,
                    estado = usuario.EstadoComoTexto(),
                    fechaAlta = usuario.FechaAlta,
                    fechaBaja = usuario.FechaBaja?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc cref="IUsuarioRepositorio.GuardarAsignacionRol" />
    public async Task GuardarAsignacionRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        AsignacionRolUsuario asignacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(asignacion);

        var existe = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExisteRolUsuario,
            new { usuarioId, rolId = asignacion.RolId },
            ct).ConfigureAwait(false);

        var sql = existe > 0 ? SqlActualizarRolUsuario : SqlInsertarRolUsuario;
        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    usuarioId,
                    rolId = asignacion.RolId,
                    desde = asignacion.Desde,
                    hasta = asignacion.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    asignadoPor = asignacion.AsignadoPor,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task ActualizarCierreRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        Guid rolId,
        DateOnly fechaRetiro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCierreRol,
                new { usuarioId, rolId, fechaRetiro },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarVigenciaRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        Guid rolId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarVigenciaRol,
                new { usuarioId, rolId, desde, hasta },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> EsAdministradorVigente(
        Guid usuarioId,
        CancellationToken ct = default)
    {
        var autorizado = await _consultas.ConsultarEscalar<long>(
            SqlEsAdministradorVigente,
            new
            {
                usuarioId,
                rolAdmin = Rol.NombreAdministradorSistema,
                rolAuditor = Rol.NombreAuditor,
                permisoAdmin = Rol.PermisoAdministrarUsuariosYRoles,
            },
            ct).ConfigureAwait(false);

        return autorizado != 0;
    }

    /// <inheritdoc />
    public async Task<bool> ExistenUsuariosHumanos(CancellationToken ct = default)
    {
        var conteo = await _consultas.ConsultarEscalar<long>(
            SqlContarUsuariosHumanos,
            new { usuarioSistemaId = Usuario.UsuarioSistemaId },
            ct).ConfigureAwait(false);

        return conteo > 0;
    }

    /// <inheritdoc />
    public async Task<bool> ExistenUsuariosHumanos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var conteo = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlContarUsuariosHumanos,
            new { usuarioSistemaId = Usuario.UsuarioSistemaId },
            ct).ConfigureAwait(false);

        return conteo > 0;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlObtenerFechaOperativaAbierta,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<AutorizacionActorAcceso> ObtenerAutorizacionActorEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var activo = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlUsuarioActivo,
            new { usuarioId },
            ct).ConfigureAwait(false) > 0;

        var roles = await ConsultaSql.ConsultarEnTransaccion<string>(
            transaccion,
            SqlRolesVigentesActorEnFecha,
            new { usuarioId, fechaOperativa },
            ct).ConfigureAwait(false);

        var permisos = await ConsultaSql.ConsultarEnTransaccion<string>(
            transaccion,
            SqlPermisosVigentesActorEnFecha,
            new { usuarioId, fechaOperativa },
            ct).ConfigureAwait(false);

        return new AutorizacionActorAcceso(
            activo,
            new HashSet<string>(roles, StringComparer.Ordinal),
            new HashSet<string>(permisos, StringComparer.Ordinal));
    }

    /// <inheritdoc />
    public async Task<bool> TieneRolVigenteEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        string nombreRol,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreRol);

        var conteo = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlTieneRolVigenteEnFecha,
            new { usuarioId, nombreRol, fechaOperativa },
            ct).ConfigureAwait(false);

        return conteo > 0;
    }

    /// <inheritdoc />
    public async Task<int> ContarOtrosAdministradoresActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid excluirUsuarioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var conteo = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlContarOtrosAdministradoresActivos,
            new
            {
                excluirUsuarioId,
                usuarioSistemaId = Usuario.UsuarioSistemaId,
                nombreRolAdmin = Rol.NombreAdministradorSistema,
                fechaOperativa,
            },
            ct).ConfigureAwait(false);

        return checked((int)conteo);
    }

    /// <inheritdoc />
    public Task ActualizarEstadoYFechaBaja(
        ITransaccionUnidadDeTrabajo transaccion,
        Usuario usuario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(usuario);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstadoYFechaBaja,
                new
                {
                    usuarioId = usuario.UsuarioId,
                    estado = usuario.EstadoComoTexto(),
                    fechaBaja = usuario.FechaBaja?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task<int> CerrarSuplenciasVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        Guid cerradoPor,
        DateOnly fechaCierre,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlCerrarSuplenciasVigentes,
                new { usuarioId, cerradoPor, fechaCierre },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task<int> CerrarSesionesActivas(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        DateTimeOffset finUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlCerrarSesionesActivas,
                new
                {
                    usuarioId,
                    finUtc = finUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    sesionSistemaId = SesionUsuario.SesionTecnicaSistemaId,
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

        var conteo = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlContarIntentosFallidosRecientes,
            new { usuarioId },
            ct).ConfigureAwait(false);

        return checked((int)conteo);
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

    private sealed record FilaUsuarioRol(
        Guid RolId,
        DateOnly Desde,
        string? HastaTexto,
        Guid AsignadoPor);
}
