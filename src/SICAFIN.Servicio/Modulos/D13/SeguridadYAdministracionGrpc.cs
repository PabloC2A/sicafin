using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.D13;

/// <summary>
/// Adaptador gRPC del módulo D13 Seguridad y administración (<c>SCRUM-31</c>, <c>SCRUM-32</c>);
/// delega toda la lógica de negocio en los servicios de aplicación y mantiene el límite de tasa
/// diferenciado entre autenticación anónima y administración autenticada.
/// </summary>
public sealed partial class SeguridadYAdministracionGrpc(
    ServicioIniciarSesion servicioIniciarSesion,
    ServicioAdministrarUsuariosYRoles servicioAdministrarUsuariosYRoles,
    ValidadorSesion validadorSesion,
    ILogger<SeguridadYAdministracionGrpc> logger) : ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionBase
{
    private const string CodigoCredenciales = "E-SEG-CREDENCIALES";
    private const string MensajeCredencialesUniforme =
        "No se pudo iniciar sesión. Verifique sus credenciales. Si el problema persiste, contacte al administrador.";

    /// <summary>Inicia sesión sin token previo (<c>[AllowAnonymous]</c>, CA-1).</summary>
    [AllowAnonymous]
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaAutenticacion)]
    public override async Task<IniciarSesionRespuesta> IniciarSesion(
        IniciarSesionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId))
        {
            return new IniciarSesionRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = "E-COM-COMANDO-ID",
                    Mensaje = "El identificador del comando no tiene el formato UUID requerido.",
                    Tipo = TipoError.Funcional,
                },
            };
        }

        var ipRemota = context.GetHttpContext().Connection.RemoteIpAddress;
        var ip = ipRemota is not null
            ? (ipRemota.IsIPv4MappedToIPv6 ? ipRemota.MapToIPv4() : ipRemota).ToString()
            : (string.IsNullOrWhiteSpace(request.Ip) ? "local" : request.Ip);

        var resultado = await servicioIniciarSesion.IniciarSesionParaServicio(
            new IniciarSesionComando(
                comandoId,
                request.NombreUsuario,
                request.Contrasenia,
                ip,
                request.Dispositivo),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Sesion is null)
        {
            if (DebeProyectarseComoCredenciales(resultado))
            {
                LogInicioSesionRechazado(
                    logger,
                    ModuloComun.SanitizarDetalle(request.NombreUsuario),
                    ip,
                    resultado.CodigoError ?? CodigoCredenciales);

                return new IniciarSesionRespuesta
                {
                    Exito = false,
                    Error = new Error
                    {
                        Codigo = CodigoCredenciales,
                        Mensaje = MensajeCredencialesUniforme,
                        Tipo = TipoError.Funcional,
                    },
                };
            }

            return new IniciarSesionRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = resultado.CodigoError ?? CodigoCredenciales,
                    Mensaje = resultado.MensajeError ?? "No se pudo iniciar sesión.",
                    Tipo = resultado.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
                },
            };
        }

        var sesion = resultado.Sesion;
        if (!string.IsNullOrEmpty(sesion.TokenSesion))
        {
            validadorSesion.RegistrarActividad(sesion.SesionUsuarioId);
        }

        var respuesta = new IniciarSesionRespuesta
        {
            Exito = true,
            SesionUsuarioId = sesion.SesionUsuarioId.ToString("D"),
            UsuarioId = sesion.UsuarioId.ToString("D"),
            NombreUsuario = sesion.NombreUsuario,
            TokenSesion = sesion.TokenSesion ?? string.Empty,
            InicioUtc = sesion.InicioUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        };
        respuesta.Roles.AddRange(sesion.Roles);
        respuesta.Permisos.AddRange(sesion.Permisos);
        return respuesta;
    }

    /// <summary>Crea un usuario activo con clave inicial Argon2id y roles compatibles (SCRUM-32 CA-1).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CrearUsuarioRespuesta> CrearUsuario(
        CrearUsuarioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new CrearUsuarioRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.PersonaId, out var personaId))
        {
            return new CrearUsuarioRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-010", "El identificador de persona no tiene formato UUID válido."),
            };
        }

        DateOnly? fechaAlta = null;
        if (!string.IsNullOrWhiteSpace(request.FechaAlta))
        {
            if (!TryParsearFecha(request.FechaAlta, out var fechaParseada))
            {
                return new CrearUsuarioRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-010", "La fecha de alta debe usar el formato yyyy-MM-dd."),
                };
            }

            fechaAlta = fechaParseada;
        }

        var rolesSolicitados = new List<AsignacionRolSolicitada>(request.Roles.Count);
        foreach (var item in request.Roles)
        {
            if (!TryParsearUuid(item.RolId, out var rolId) || !TryParsearFecha(item.Desde, out var desde))
            {
                return new CrearUsuarioRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-014", "Cada rol inicial requiere identificador UUID y fecha desde yyyy-MM-dd."),
                };
            }

            if (!TryParsearFechaOpcional(item.Hasta, out var hasta))
            {
                return new CrearUsuarioRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-014", "La fecha hasta del rol debe usar el formato yyyy-MM-dd."),
                };
            }

            rolesSolicitados.Add(new AsignacionRolSolicitada(rolId, desde, hasta));
        }

        var resultado = await servicioAdministrarUsuariosYRoles.CrearUsuarioParaServicio(
            new CrearUsuarioComando(
                comandoId,
                personaId,
                request.NombreUsuario,
                request.ContraseniaInicial,
                request.SegundoFactorActivo,
                fechaAlta,
                rolesSolicitados),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CrearUsuarioRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        var datos = resultado.Datos;
        var respuesta = new CrearUsuarioRespuesta
        {
            Exito = true,
            UsuarioId = datos.UsuarioId.ToString("D"),
            PersonaId = datos.PersonaId.ToString("D"),
            NombreUsuario = datos.NombreUsuario,
            Estado = datos.Estado,
            FechaAlta = FormatearFecha(datos.FechaAlta),
        };
        respuesta.Roles.AddRange(datos.Roles.Select(MapearAsignacion));
        return respuesta;
    }

    /// <summary>Asigna un rol con vigencia a un usuario existente (SCRUM-32 CA-4, CA-8).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<AsignarRolRespuesta> AsignarRol(
        AsignarRolSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new AsignarRolRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.UsuarioId, out var usuarioId) || !TryParsearUuid(request.RolId, out var rolId))
        {
            return new AsignarRolRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-014", "Los identificadores de usuario y rol deben ser UUID válidos."),
            };
        }

        if (!TryParsearFecha(request.Desde, out var desde) || !TryParsearFechaOpcional(request.Hasta, out var hasta))
        {
            return new AsignarRolRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-014", "Las fechas de vigencia del rol deben usar formato yyyy-MM-dd."),
            };
        }

        var resultado = await servicioAdministrarUsuariosYRoles.AsignarRolParaServicio(
            new AsignarRolComando(comandoId, usuarioId, rolId, desde, hasta),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new AsignarRolRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        return new AsignarRolRespuesta
        {
            Exito = true,
            Asignacion = MapearAsignacion(resultado.Datos),
        };
    }

    /// <summary>Retira un rol del usuario registrando la fecha de cierre (SCRUM-32 Flujo 1a CA-2).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RetirarRolRespuesta> RetirarRol(
        RetirarRolSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new RetirarRolRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.UsuarioId, out var usuarioId) || !TryParsearUuid(request.RolId, out var rolId))
        {
            return new RetirarRolRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-011", "Los identificadores de usuario y rol deben ser UUID válidos."),
            };
        }

        if (!TryParsearFecha(request.FechaRetiro, out var fechaRetiro))
        {
            return new RetirarRolRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-014", "La fecha de retiro del rol debe usar el formato yyyy-MM-dd."),
            };
        }

        var resultado = await servicioAdministrarUsuariosYRoles.RetirarRolParaServicio(
            new RetirarRolComando(comandoId, usuarioId, rolId, fechaRetiro),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new RetirarRolRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        return new RetirarRolRespuesta
        {
            Exito = true,
            Asignacion = MapearAsignacion(resultado.Datos),
        };
    }

    /// <summary>Crea un rol con permisos e incompatibilidades RBAC (SCRUM-32 Flujo 1b CA-3).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CrearRolRespuesta> CrearRol(
        CrearRolSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new CrearRolRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        var incompatibles = new List<Guid>(request.RolesIncompatiblesId.Count);
        foreach (var textoId in request.RolesIncompatiblesId)
        {
            if (!TryParsearUuid(textoId, out var incompatibleId))
            {
                return new CrearRolRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-019", "Todos los roles incompatibles deben tener formato UUID válido."),
                };
            }

            incompatibles.Add(incompatibleId);
        }

        var permisos = request.Permisos
            .Select(p => new PermisoRolSolicitado(p.Permiso, p.MontoLimite?.Centavos ?? 0))
            .ToArray();

        var resultado = await servicioAdministrarUsuariosYRoles.CrearRolParaServicio(
            new CrearRolComando(comandoId, request.Nombre, permisos, incompatibles),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CrearRolRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        var datos = resultado.Datos;
        var respuesta = new CrearRolRespuesta
        {
            Exito = true,
            RolId = datos.RolId.ToString("D"),
            Nombre = datos.Nombre,
        };
        respuesta.Permisos.AddRange(datos.Permisos.Select(p => new PermisoRolContrato
        {
            Permiso = p.Permiso,
            MontoLimite = new Dinero { Centavos = p.MontoLimiteCentavos },
        }));
        respuesta.RolesIncompatiblesId.AddRange(datos.RolesIncompatiblesId.Select(id => id.ToString("D")));
        return respuesta;
    }

    /// <summary>Registra la suplencia temporal del Representante Legal asumiendo Oficial de Cumplimiento (SCRUM-32 CA-7..CA-13).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarSuplenciaRespuesta> RegistrarSuplencia(
        RegistrarSuplenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new RegistrarSuplenciaRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.UsuarioSuplenteId, out var usuarioSuplenteId)
            || !TryParsearUuid(request.RolTitularId, out var rolTitularId)
            || !TryParsearUuid(request.RolSuplidoId, out var rolSuplidoId))
        {
            return new RegistrarSuplenciaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-017", "Los identificadores de suplente, rol titular y rol suplido deben ser UUID válidos."),
            };
        }

        Guid? resolucionId = null;
        if (!string.IsNullOrWhiteSpace(request.ResolucionOrganoControlId))
        {
            if (!TryParsearUuid(request.ResolucionOrganoControlId, out var resParseada))
            {
                return new RegistrarSuplenciaRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-017", "La resolución del órgano de control no tiene formato UUID válido."),
                };
            }

            resolucionId = resParseada;
        }

        if (!TryParsearFecha(request.Desde, out var desde) || !TryParsearFecha(request.Hasta, out var hasta))
        {
            return new RegistrarSuplenciaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-016", "Las fechas de inicio y fin de suplencia son obligatorias en formato yyyy-MM-dd."),
            };
        }

        var resultado = await servicioAdministrarUsuariosYRoles.RegistrarSuplenciaParaServicio(
            new RegistrarSuplenciaComando(
                comandoId,
                usuarioSuplenteId,
                rolTitularId,
                rolSuplidoId,
                resolucionId,
                desde,
                hasta,
                request.Motivo,
                request.OmitirAsignacionRol),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new RegistrarSuplenciaRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        var datos = resultado.Datos;
        return new RegistrarSuplenciaRespuesta
        {
            Exito = true,
            SuplenciaRolId = datos.SuplenciaRolId.ToString("D"),
            UsuarioSuplenteId = datos.UsuarioSuplenteId.ToString("D"),
            RolTitularId = datos.RolTitularId.ToString("D"),
            RolSuplidoId = datos.RolSuplidoId.ToString("D"),
            Desde = FormatearFecha(datos.Desde),
            Hasta = FormatearFecha(datos.Hasta),
            Estado = ParsearEstadoContrato(datos.Estado),
            DiasHabiles = datos.DiasHabiles,
        };
    }

    /// <summary>Cierra (<c>FINALIZADA</c> o <c>REVOCADA</c>) una suplencia vigente con cierre atómico de rol (SCRUM-32 CA-9).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CerrarSuplenciaRespuesta> CerrarSuplencia(
        CerrarSuplenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new CerrarSuplenciaRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.SuplenciaRolId, out var suplenciaRolId))
        {
            return new CerrarSuplenciaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-016", "El identificador de la suplencia debe ser un UUID válido."),
            };
        }

        if (!TryParsearFecha(request.FechaCierre, out var fechaCierre))
        {
            return new CerrarSuplenciaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-016", "La fecha de cierre es obligatoria en formato yyyy-MM-dd."),
            };
        }

        var nuevoEstadoTexto = request.NuevoEstado switch
        {
            EstadoSuplenciaRol.Finalizada => "FINALIZADA",
            EstadoSuplenciaRol.Revocada => "REVOCADA",
            _ => string.Empty,
        };

        var resultado = await servicioAdministrarUsuariosYRoles.CerrarSuplenciaParaServicio(
            new CerrarSuplenciaComando(comandoId, suplenciaRolId, nuevoEstadoTexto, fechaCierre),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CerrarSuplenciaRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        var datos = resultado.Datos;
        return new CerrarSuplenciaRespuesta
        {
            Exito = true,
            SuplenciaRolId = datos.SuplenciaRolId.ToString("D"),
            Estado = ParsearEstadoContrato(datos.Estado),
            FechaCierre = FormatearFecha(datos.FechaCierre),
            RolSuplidoHasta = datos.RolSuplidoHasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
        };
    }

    private static bool TryParsearUuid(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto, "D", out valor) && valor != Guid.Empty;

    private static bool TryParsearFecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

    private static bool TryParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            fecha = null;
            return true;
        }

        if (TryParsearFecha(texto, out var parseada))
        {
            fecha = parseada;
            return true;
        }

        fecha = null;
        return false;
    }

    private static string FormatearFecha(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Error ErrorComandoId() =>
        CrearErrorFuncional("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.");

    private static Error CrearErrorFuncional(string codigo, string mensaje) => new()
    {
        Codigo = codigo,
        Mensaje = mensaje,
        Tipo = TipoError.Funcional,
    };

    private static Error MapearError<T>(RespuestaServicioD13<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-DAT-000",
        Mensaje = respuesta.MensajeError ?? "No se pudo completar la operación solicitada.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static AsignacionRolResultado MapearAsignacion(AsignacionRolDto asignacion) => new()
    {
        UsuarioId = asignacion.UsuarioId.ToString("D"),
        RolId = asignacion.RolId.ToString("D"),
        Desde = FormatearFecha(asignacion.Desde),
        Hasta = asignacion.Hasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
        AsignadoPor = asignacion.AsignadoPor.ToString("D"),
    };

    private static EstadoSuplenciaRol ParsearEstadoContrato(string estado) => estado switch
    {
        "VIGENTE" => EstadoSuplenciaRol.Vigente,
        "FINALIZADA" => EstadoSuplenciaRol.Finalizada,
        "REVOCADA" => EstadoSuplenciaRol.Revocada,
        _ => EstadoSuplenciaRol.NoEspecificado,
    };

    private static bool DebeProyectarseComoCredenciales(RespuestaIniciarSesion resultado) =>
        !resultado.EsErrorTecnico && resultado.CodigoError is null
            or ""
            or CodigoCredenciales
            or "E-SEG-USUARIO-BLOQUEADO"
            or "E-SEG-USUARIO-INACTIVO"
            or "E-SEG-CUENTA-TECNICA";

    [LoggerMessage(
        EventId = 1004,
        Level = LogLevel.Warning,
        Message = "Inicio de sesión rechazado para {NombreUsuario} desde {Ip} por {CodigoInterno}.")]
    private static partial void LogInicioSesionRechazado(
        ILogger logger,
        string nombreUsuario,
        string ip,
        string codigoInterno);
}
