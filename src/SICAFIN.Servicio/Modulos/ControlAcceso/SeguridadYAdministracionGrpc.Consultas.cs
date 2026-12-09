using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    /// <summary>Consulta los usuarios registrados en <c>aud_usuario</c> sin exponer credenciales.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarUsuariosRespuesta> ConsultarUsuarios(
        ConsultarUsuariosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var autorizacion = await servicioAdministrarUsuariosYRoles.AutorizarConsultaUsuariosYRoles(context.CancellationToken)
            .ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return new ConsultarUsuariosRespuesta { Error = MapearErrorAplicacion(autorizacion.Error) };
        }

        var estadoFiltro = string.IsNullOrWhiteSpace(request.Estado)
            ? null
            : request.Estado.Trim().ToUpperInvariant();
        if (estadoFiltro is not null && estadoFiltro is not ("ACTIVO" or "BLOQUEADO" or "BAJA"))
        {
            return new ConsultarUsuariosRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-010", "El estado de usuario filtrado debe ser ACTIVO, BLOQUEADO o BAJA."),
            };
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarUsuariosRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);
        var usuarios = await ejecutor.Consultar<FilaUsuario>(
            """
            SELECT u.usuario_id AS UsuarioId,
                   u.persona_id AS PersonaId,
                   u.nombre_usuario AS NombreUsuario,
                   p.identificacion AS IdentificacionPersona,
                   COALESCE(
                       NULLIF(TRIM(COALESCE(p.nombres, '') || ' ' || COALESCE(p.apellidos, '')), ''),
                       p.razon_social,
                       p.nombres) AS NombrePersona,
                   u.segundo_factor_activo AS SegundoFactorActivo,
                   u.estado AS Estado,
                   u.fecha_alta AS FechaAlta,
                   u.fecha_baja AS FechaBaja
            FROM aud_usuario u
            JOIN per_persona p ON p.persona_id = u.persona_id
            WHERE (@estado IS NULL OR u.estado = @estado)
              AND (@soloVigentes = 0 OR (u.estado = 'ACTIVO' AND u.fecha_baja IS NULL))
              AND (@patron IS NULL
                   OR u.nombre_usuario LIKE @patron ESCAPE '\'
                   OR p.identificacion LIKE @patron ESCAPE '\'
                   OR p.nombres LIKE @patron ESCAPE '\'
                   OR COALESCE(p.apellidos, '') LIKE @patron ESCAPE '\'
                   OR COALESCE(p.razon_social, '') LIKE @patron ESCAPE '\')
            ORDER BY u.nombre_usuario ASC
            LIMIT @limite;
            """,
            new
            {
                estado = estadoFiltro,
                soloVigentes = request.SoloVigentes ? 1 : 0,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var rolesPorUsuario = new Dictionary<Guid, List<AsignacionRolUsuarioResumenContrato>>();
        if (usuarios.Count > 0)
        {
            var ids = usuarios.Select(u => u.UsuarioId.ToString("D")).ToArray();
            var asignaciones = await ejecutor.Consultar<FilaAsignacionRolUsuario>(
                """
                SELECT ur.usuario_id AS UsuarioId,
                       ur.rol_id AS RolId,
                       r.nombre AS NombreRol,
                       ur.desde AS Desde,
                       ur.hasta AS Hasta,
                       ur.asignado_por AS AsignadoPor
                FROM aud_usuario_rol ur
                JOIN aud_rol r ON r.rol_id = ur.rol_id
                WHERE ur.usuario_id IN @ids
                ORDER BY ur.desde ASC, r.nombre ASC;
                """,
                new { ids },
                context.CancellationToken).ConfigureAwait(false);

            foreach (var asignacion in asignaciones)
            {
                if (!rolesPorUsuario.TryGetValue(asignacion.UsuarioId, out var lista))
                {
                    lista = [];
                    rolesPorUsuario[asignacion.UsuarioId] = lista;
                }

                lista.Add(new AsignacionRolUsuarioResumenContrato
                {
                    RolId = asignacion.RolId.ToString("D"),
                    NombreRol = asignacion.NombreRol,
                    Desde = FormatearFecha(asignacion.Desde),
                    Hasta = FormatearFechaOpcional(asignacion.Hasta),
                    AsignadoPor = asignacion.AsignadoPor.ToString("D"),
                });
            }
        }

        var respuesta = new ConsultarUsuariosRespuesta { Exito = true };
        foreach (var u in usuarios)
        {
            var item = new UsuarioResumenContrato
            {
                UsuarioId = u.UsuarioId.ToString("D"),
                PersonaId = u.PersonaId.ToString("D"),
                NombreUsuario = u.NombreUsuario,
                IdentificacionPersona = u.IdentificacionPersona,
                NombrePersona = u.NombrePersona,
                SegundoFactorActivo = u.SegundoFactorActivo,
                Estado = u.Estado,
                FechaAlta = FormatearFecha(u.FechaAlta),
                FechaBaja = FormatearFechaOpcional(u.FechaBaja),
            };
            if (rolesPorUsuario.TryGetValue(u.UsuarioId, out var roles))
            {
                item.Roles.AddRange(roles);
            }

            respuesta.Usuarios.Add(item);
        }

        return respuesta;
    }

    /// <summary>Consulta los roles registrados en <c>aud_rol</c> junto con sus permisos e incompatibilidades.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarRolesRespuesta> ConsultarRoles(
        ConsultarRolesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var autorizacion = await servicioAdministrarUsuariosYRoles.AutorizarConsultaUsuariosYRoles(context.CancellationToken)
            .ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return new ConsultarRolesRespuesta { Error = MapearErrorAplicacion(autorizacion.Error) };
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarRolesRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);
        var roles = await ejecutor.Consultar<FilaRolConsulta>(
            """
            SELECT rol_id AS RolId,
                   nombre AS Nombre
            FROM aud_rol
            WHERE (@patron IS NULL OR nombre LIKE @patron ESCAPE '\')
            ORDER BY nombre ASC
            LIMIT @limite;
            """,
            new
            {
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var permisosPorRol = new Dictionary<Guid, List<PermisoRolContrato>>();
        var incompatiblesPorRol = new Dictionary<Guid, HashSet<Guid>>();

        if (roles.Count > 0)
        {
            var ids = roles.Select(r => r.RolId.ToString("D")).ToArray();
            var permisos = await ejecutor.Consultar<FilaPermisoRol>(
                """
                SELECT rol_id AS RolId,
                       permiso AS Permiso,
                       monto_limite AS MontoLimiteCentavos
                FROM aud_rol_permiso
                WHERE rol_id IN @ids
                ORDER BY permiso ASC;
                """,
                new { ids },
                context.CancellationToken).ConfigureAwait(false);

            foreach (var p in permisos)
            {
                if (!permisosPorRol.TryGetValue(p.RolId, out var lista))
                {
                    lista = [];
                    permisosPorRol[p.RolId] = lista;
                }

                lista.Add(new PermisoRolContrato
                {
                    Permiso = p.Permiso,
                    MontoLimite = new Dinero { Centavos = p.MontoLimiteCentavos },
                });
            }

            var incompatibilidades = await ejecutor.Consultar<FilaIncompatibilidadRol>(
                """
                SELECT rol_id AS RolId,
                       rol_incompatible_id AS RolIncompatibleId
                FROM aud_incompatibilidad_rol
                WHERE rol_id IN @ids
                   OR rol_incompatible_id IN @ids;
                """,
                new { ids },
                context.CancellationToken).ConfigureAwait(false);

            foreach (var inc in incompatibilidades)
            {
                RegistrarIncompatibilidad(incompatiblesPorRol, inc.RolId, inc.RolIncompatibleId);
                RegistrarIncompatibilidad(incompatiblesPorRol, inc.RolIncompatibleId, inc.RolId);
            }
        }

        var respuesta = new ConsultarRolesRespuesta { Exito = true };
        foreach (var r in roles)
        {
            var item = new RolResumenContrato
            {
                RolId = r.RolId.ToString("D"),
                Nombre = r.Nombre,
            };
            if (permisosPorRol.TryGetValue(r.RolId, out var permisos))
            {
                item.Permisos.AddRange(permisos);
            }

            if (incompatiblesPorRol.TryGetValue(r.RolId, out var incompatibles))
            {
                item.RolesIncompatiblesId.AddRange(incompatibles
                    .Select(id => id.ToString("D"))
                    .OrderBy(static id => id, StringComparer.Ordinal));
            }

            respuesta.Roles.Add(item);
        }

        return respuesta;
    }

    /// <summary>Consulta las suplencias temporales registradas en <c>aud_suplencia_rol</c>.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarSuplenciasRespuesta> ConsultarSuplencias(
        ConsultarSuplenciasSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var autorizacion = await servicioAdministrarUsuariosYRoles.AutorizarConsultaSuplencias(context.CancellationToken)
            .ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return new ConsultarSuplenciasRespuesta { Exito = false, Error = MapearErrorAplicacion(autorizacion.Error) };
        }

        if (!TryParsearUuidOpcional(
            request.UsuarioSuplenteId,
            "E-AUD-017",
            "El identificador del usuario suplente no tiene formato UUID válido.",
            out var usuarioSuplenteId,
            out var errorUsuario))
        {
            return new ConsultarSuplenciasRespuesta { Exito = false, Error = errorUsuario };
        }

        string? estadoFiltro = null;
        if (request.Estado != EstadoSuplenciaRol.NoEspecificado)
        {
            estadoFiltro = request.Estado switch
            {
                EstadoSuplenciaRol.Vigente => "VIGENTE",
                EstadoSuplenciaRol.Finalizada => "FINALIZADA",
                EstadoSuplenciaRol.Revocada => "REVOCADA",
                _ => null,
            };
            if (estadoFiltro is null)
            {
                return new ConsultarSuplenciasRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-016", "El estado de suplencia indicado para el filtro no es válido."),
                };
            }
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarSuplenciasRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);
        var suplencias = await ejecutor.Consultar<FilaSuplencia>(
            """
            SELECT sr.suplencia_rol_id AS SuplenciaRolId,
                   sr.usuario_suplente_id AS UsuarioSuplenteId,
                   us.nombre_usuario AS NombreUsuarioSuplente,
                   sr.rol_titular_id AS RolTitularId,
                   rt.nombre AS NombreRolTitular,
                   sr.rol_suplido_id AS RolSuplidoId,
                   rs.nombre AS NombreRolSuplido,
                   sr.resolucion_organo_control_id AS ResolucionOrganoControlId,
                   COALESCE(res.numero, '') AS NumeroResolucion,
                   sr.desde AS Desde,
                   sr.hasta AS Hasta,
                   sr.motivo AS Motivo,
                   sr.estado AS Estado,
                   sr.registrado_por AS RegistradoPor,
                   sr.cerrado_por AS CerradoPor,
                   sr.fecha_cierre AS FechaCierre
            FROM aud_suplencia_rol sr
            JOIN aud_usuario us ON us.usuario_id = sr.usuario_suplente_id
            JOIN aud_rol rt ON rt.rol_id = sr.rol_titular_id
            JOIN aud_rol rs ON rs.rol_id = sr.rol_suplido_id
            LEFT JOIN gob_resolucion_organo res ON res.resolucion_id = sr.resolucion_organo_control_id
            WHERE (@usuarioSuplenteId IS NULL OR sr.usuario_suplente_id = @usuarioSuplenteId)
              AND (@estado IS NULL OR sr.estado = @estado)
              AND (@soloVigentes = 0 OR sr.estado = 'VIGENTE')
              AND (@patron IS NULL
                   OR us.nombre_usuario LIKE @patron ESCAPE '\'
                   OR rt.nombre LIKE @patron ESCAPE '\'
                   OR rs.nombre LIKE @patron ESCAPE '\'
                   OR sr.motivo LIKE @patron ESCAPE '\'
                   OR COALESCE(res.numero, '') LIKE @patron ESCAPE '\')
            ORDER BY sr.desde DESC, sr.suplencia_rol_id DESC
            LIMIT @limite;
            """,
            new
            {
                usuarioSuplenteId,
                estado = estadoFiltro,
                soloVigentes = request.SoloVigentes ? 1 : 0,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var respuesta = new ConsultarSuplenciasRespuesta { Exito = true };
        respuesta.Suplencias.AddRange(suplencias.Select(s => new SuplenciaResumenContrato
        {
            SuplenciaRolId = s.SuplenciaRolId.ToString("D"),
            UsuarioSuplenteId = s.UsuarioSuplenteId.ToString("D"),
            NombreUsuarioSuplente = s.NombreUsuarioSuplente,
            RolTitularId = s.RolTitularId.ToString("D"),
            NombreRolTitular = s.NombreRolTitular,
            RolSuplidoId = s.RolSuplidoId.ToString("D"),
            NombreRolSuplido = s.NombreRolSuplido,
            ResolucionOrganoControlId = s.ResolucionOrganoControlId?.ToString("D") ?? string.Empty,
            NumeroResolucion = s.NumeroResolucion,
            Desde = FormatearFecha(s.Desde),
            Hasta = FormatearFecha(s.Hasta),
            Motivo = s.Motivo,
            Estado = ParsearEstadoContrato(s.Estado),
            RegistradoPor = s.RegistradoPor.ToString("D"),
            CerradoPor = s.CerradoPor?.ToString("D") ?? string.Empty,
            FechaCierre = FormatearFechaOpcional(s.FechaCierre),
        }));
        return respuesta;
    }

    private static void RegistrarIncompatibilidad(
        Dictionary<Guid, HashSet<Guid>> diccionario,
        Guid origen,
        Guid incompatible)
    {
        if (!diccionario.TryGetValue(origen, out var conjunto))
        {
            conjunto = [];
            diccionario[origen] = conjunto;
        }

        conjunto.Add(incompatible);
    }

    private sealed class FilaUsuario
    {
        public Guid UsuarioId { get; init; }
        public Guid PersonaId { get; init; }
        public string NombreUsuario { get; init; } = string.Empty;
        public string IdentificacionPersona { get; init; } = string.Empty;
        public string NombrePersona { get; init; } = string.Empty;
        public bool SegundoFactorActivo { get; init; }
        public string Estado { get; init; } = string.Empty;
        public DateOnly FechaAlta { get; init; }
        public DateOnly? FechaBaja { get; init; }
    }

    private sealed class FilaAsignacionRolUsuario
    {
        public Guid UsuarioId { get; init; }
        public Guid RolId { get; init; }
        public string NombreRol { get; init; } = string.Empty;
        public DateOnly Desde { get; init; }
        public DateOnly? Hasta { get; init; }
        public Guid AsignadoPor { get; init; }
    }

    private sealed class FilaRolConsulta
    {
        public Guid RolId { get; init; }
        public string Nombre { get; init; } = string.Empty;
    }

    private sealed class FilaPermisoRol
    {
        public Guid RolId { get; init; }
        public string Permiso { get; init; } = string.Empty;
        public long MontoLimiteCentavos { get; init; }
    }

    private sealed class FilaIncompatibilidadRol
    {
        public Guid RolId { get; init; }
        public Guid RolIncompatibleId { get; init; }
    }

    private sealed class FilaSuplencia
    {
        public Guid SuplenciaRolId { get; init; }
        public Guid UsuarioSuplenteId { get; init; }
        public string NombreUsuarioSuplente { get; init; } = string.Empty;
        public Guid RolTitularId { get; init; }
        public string NombreRolTitular { get; init; } = string.Empty;
        public Guid RolSuplidoId { get; init; }
        public string NombreRolSuplido { get; init; } = string.Empty;
        public Guid? ResolucionOrganoControlId { get; init; }
        public string NumeroResolucion { get; init; } = string.Empty;
        public DateOnly Desde { get; init; }
        public DateOnly Hasta { get; init; }
        public string Motivo { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public Guid RegistradoPor { get; init; }
        public Guid? CerradoPor { get; init; }
        public DateOnly? FechaCierre { get; init; }
    }
}
