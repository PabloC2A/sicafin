using System.Globalization;
using Google.Protobuf.Collections;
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
/// Adaptador gRPC del módulo D13 Seguridad y administración (<c>SCRUM-31</c>, <c>SCRUM-32</c>,
/// <c>SCRUM-34</c>, <c>SCRUM-35</c>, <c>SCRUM-36</c>); delega toda la lógica de negocio en los servicios de aplicación
/// y mantiene el límite de tasa diferenciado entre autenticación anónima y administración autenticada.
/// </summary>
public sealed partial class SeguridadYAdministracionGrpc(
    ServicioIniciarSesion servicioIniciarSesion,
    ServicioAdministrarUsuariosYRoles servicioAdministrarUsuariosYRoles,
    ServicioDesbloquearODarDeBajaAUnUsuario servicioDesbloquearODarDeBaja,
    ServicioConfigurarInstitucionYOficinas servicioConfigurarInstitucion,
    ServicioMantenerCatalogosExternos servicioCatalogosExternos,
    ServicioConfigurarCajasYTiposDeTransaccion servicioConfigurarCajasYTipos,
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

    /// <summary>Desbloquea un usuario bloqueado o registra su baja definitiva (<c>CU-D13.9</c>, <c>SCRUM-142</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<GestionarAccesoUsuarioRespuesta> GestionarAccesoUsuario(
        GestionarAccesoUsuarioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new GestionarAccesoUsuarioRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.UsuarioId, out var usuarioId))
        {
            return new GestionarAccesoUsuarioRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SEG-USUARIO-OBLIGATORIO", "El identificador del usuario debe ser un UUID válido."),
            };
        }

        AccionAccesoUsuario accion;
        switch (request.Accion)
        {
            case AccionAccesoUsuarioContrato.AccionAccesoUsuarioDesbloquear:
                accion = AccionAccesoUsuario.Desbloquear;
                break;
            case AccionAccesoUsuarioContrato.AccionAccesoUsuarioDarDeBaja:
                accion = AccionAccesoUsuario.DarDeBaja;
                break;
            default:
                return new GestionarAccesoUsuarioRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-SEG-ACCION-INVALIDA", "La acción de acceso solicitada no es válida."),
                };
        }

        DateOnly? fechaBaja = null;
        if (!string.IsNullOrWhiteSpace(request.FechaBaja))
        {
            if (!TryParsearFecha(request.FechaBaja, out var fechaParseada))
            {
                return new GestionarAccesoUsuarioRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-SEG-FECHA-BAJA-INVALIDA", "La fecha de baja debe usar el formato yyyy-MM-dd."),
                };
            }

            fechaBaja = fechaParseada;
        }

        var resultado = await servicioDesbloquearODarDeBaja.GestionarAccesoParaServicio(
            new GestionarAccesoUsuarioComando(comandoId, usuarioId, accion, fechaBaja),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new GestionarAccesoUsuarioRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        var datos = resultado.Datos;
        return new GestionarAccesoUsuarioRespuesta
        {
            Exito = true,
            UsuarioId = datos.UsuarioId.ToString("D"),
            NombreUsuario = datos.NombreUsuario,
            Estado = datos.Estado,
            FechaBaja = datos.FechaBaja is { } fb ? FormatearFecha(fb) : string.Empty,
            RequiereCambioClave = datos.RequiereCambioClave,
            IntentosFallidosActuales = datos.IntentosFallidosActuales,
            RolesCerrados = datos.RolesCerrados,
            SesionesCerradas = datos.SesionesCerradas,
        };
    }

    /// <summary>Configura la institución única, su oficina activa y su vínculo común (CU-D13.3 CA-1).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConfigurarInstitucionRespuesta> ConfigurarInstitucion(
        ConfigurarInstitucionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new ConfigurarInstitucionRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (request.Institucion is null || request.Oficina is null || request.VinculoComun is null)
        {
            return new ConfigurarInstitucionRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-DATOS-INCOMPLETOS", "Debe enviar institución, oficina y vínculo común."),
            };
        }

        var inst = request.Institucion;
        if (!TryParsearFecha(inst.FechaResolucion, out var fechaResolucion)
            || !TryParsearFecha(inst.FechaLimiteRegularizacion, out var fechaLimite)
            || !TryParsearFechaOpcional(inst.FechaUltimaActualizacionUafe, out var fechaUafe))
        {
            return new ConfigurarInstitucionRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas institucionales deben tener formato AAAA-MM-DD."),
            };
        }

        if (!TryParsearVinculoSolicitud(request.VinculoComun, out var vinculoSolicitud, out var errorVinculo))
        {
            return new ConfigurarInstitucionRespuesta { Exito = false, Error = errorVinculo };
        }

        var resultado = await servicioConfigurarInstitucion.ConfigurarInstitucionParaServicio(
            new ConfigurarInstitucionComando(
                comandoId,
                new DatosInstitucionSolicitud(
                    inst.Ruc,
                    inst.Denominacion,
                    ConvertirTipoEntidadTexto(inst.TipoEntidad),
                    inst.ResolucionSeps,
                    fechaResolucion,
                    inst.CodigoCatastro,
                    inst.CodigoUafe,
                    fechaUafe,
                    ConvertirEstadoJuridicoTexto(inst.EstadoJuridico),
                    ConvertirEstadoRegularizacionTexto(inst.EstadoRegularizacion),
                    fechaLimite,
                    inst.SeguroDepositos,
                    inst.Telefono,
                    inst.CorreoElectronico,
                    ConvertirReglaGaranteTexto(inst.ReglaSocioGarante),
                    inst.ExigeAprobacionAsiento,
                    inst.ExigeTestigoArqueo),
                new DatosOficinaSolicitud(
                    request.Oficina.ParroquiaId,
                    request.Oficina.CodigoSeps,
                    request.Oficina.Direccion,
                    request.Oficina.Referencia,
                    request.Oficina.ExhibeAutorizacion),
                vinculoSolicitud!),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ConfigurarInstitucionRespuesta { Exito = false, Error = MapearErrorInstitucion(resultado) };
        }

        return new ConfigurarInstitucionRespuesta
        {
            Exito = true,
            Institucion = MapearInstitucionContrato(resultado.Datos.Institucion),
            Oficina = MapearOficinaContrato(resultado.Datos.Oficina),
            VinculoComun = MapearVinculoContrato(resultado.Datos.VinculoComun),
        };
    }

    /// <summary>Actualiza la dirección y datos operativos de la única oficina (Flujo 1a CA-2).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ActualizarOficinaRespuesta> ActualizarOficina(
        ActualizarOficinaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new ActualizarOficinaRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.OficinaId, out var oficinaId))
        {
            return new ActualizarOficinaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-OFICINA-ID", "El identificador de la oficina no tiene el formato UUID requerido."),
            };
        }

        var resultado = await servicioConfigurarInstitucion.ActualizarOficinaParaServicio(
            new ActualizarOficinaComando(
                comandoId,
                oficinaId,
                request.Direccion,
                string.IsNullOrWhiteSpace(request.Referencia) ? null : request.Referencia,
                string.IsNullOrWhiteSpace(request.ParroquiaId) ? null : request.ParroquiaId,
                request.HasExhibeAutorizacion ? request.ExhibeAutorizacion : null),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ActualizarOficinaRespuesta { Exito = false, Error = MapearErrorInstitucion(resultado) };
        }

        return new ActualizarOficinaRespuesta
        {
            Exito = true,
            Oficina = MapearOficinaContrato(resultado.Datos),
        };
    }

    /// <summary>Cierra la vigencia del vínculo común anterior y registra uno nuevo compatible (Flujo 1b CA-3).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CambiarVinculoComunRespuesta> CambiarVinculoComun(
        CambiarVinculoComunSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new CambiarVinculoComunRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.InstitucionId, out var institucionId))
        {
            return new CambiarVinculoComunRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-INSTITUCION-ID", "El identificador de la institución no tiene el formato UUID requerido."),
            };
        }

        if (!TryParsearFecha(request.FechaCierreAnterior, out var fechaCierre))
        {
            return new CambiarVinculoComunRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "La fecha de cierre debe expresarse en formato AAAA-MM-DD."),
            };
        }

        if (request.NuevoVinculo is null)
        {
            return new CambiarVinculoComunRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-DATOS-INCOMPLETOS", "Debe enviar los datos del nuevo vínculo común."),
            };
        }

        if (!TryParsearVinculoSolicitud(request.NuevoVinculo, out var vinculoSolicitud, out var errorVinculo))
        {
            return new CambiarVinculoComunRespuesta { Exito = false, Error = errorVinculo };
        }

        var resultado = await servicioConfigurarInstitucion.CambiarVinculoComunParaServicio(
            new CambiarVinculoComunComando(comandoId, institucionId, fechaCierre, vinculoSolicitud!),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CambiarVinculoComunRespuesta { Exito = false, Error = MapearErrorInstitucion(resultado) };
        }

        return new CambiarVinculoComunRespuesta
        {
            Exito = true,
            VinculoCerrado = MapearVinculoContrato(resultado.Datos.VinculoCerrado),
            VinculoVigente = MapearVinculoContrato(resultado.Datos.VinculoVigente),
        };
    }

    /// <summary>Consulta la configuración institucional vigente, su oficina única y su historial de vínculos.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ObtenerConfiguracionInstitucionalRespuesta> ObtenerConfiguracionInstitucional(
        ObtenerConfiguracionInstitucionalSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var resultado = await servicioConfigurarInstitucion
            .ObtenerConfiguracionInstitucionalParaServicio(context.CancellationToken)
            .ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ObtenerConfiguracionInstitucionalRespuesta
            {
                Exito = false,
                Error = MapearErrorInstitucion(resultado),
            };
        }

        var datos = resultado.Datos;
        var respuesta = new ObtenerConfiguracionInstitucionalRespuesta
        {
            Exito = true,
            Configurada = datos.Configurada,
        };

        if (datos.Institucion is not null)
        {
            respuesta.Institucion = MapearInstitucionContrato(datos.Institucion);
        }

        if (datos.Oficina is not null)
        {
            respuesta.Oficina = MapearOficinaContrato(datos.Oficina);
        }

        if (datos.VinculoVigente is not null)
        {
            respuesta.VinculoVigente = MapearVinculoContrato(datos.VinculoVigente);
        }

        foreach (var item in datos.HistorialVinculos)
        {
            respuesta.HistorialVinculos.Add(MapearVinculoContrato(item));
        }

        return respuesta;
    }

    private static Error MapearErrorInstitucion<T>(RespuestaServicioInstitucion<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-DAT-000",
        Mensaje = respuesta.MensajeError ?? "No se pudo completar la operación institucional solicitada.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static bool TryParsearVinculoSolicitud(
        VinculoComunDatosContrato contrato,
        out DatosVinculoComunSolicitud? solicitud,
        out Error? error)
    {
        if (!TryParsearFecha(contrato.VigenteDesde, out var desde)
            || !TryParsearFechaOpcional(contrato.VigenteHasta, out var hasta))
        {
            solicitud = null;
            error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas del vínculo común deben tener formato AAAA-MM-DD.");
            return false;
        }

        solicitud = new DatosVinculoComunSolicitud(
            ConvertirTipoVinculoTexto(contrato.Tipo),
            contrato.EntidadReferencia,
            contrato.DocumentoLegal,
            desde,
            hasta);
        error = null;
        return true;
    }

    private static InstitucionDatosContrato MapearInstitucionContrato(InstitucionDto dto) => new()
    {
        InstitucionId = dto.InstitucionId.ToString("D"),
        Ruc = dto.Ruc,
        Denominacion = dto.Denominacion,
        TipoEntidad = dto.TipoEntidad switch
        {
            "COMUNAL" => TipoEntidadInstitucionContrato.TipoEntidadInstitucionComunal,
            "AHORRO" => TipoEntidadInstitucionContrato.TipoEntidadInstitucionAhorro,
            _ => TipoEntidadInstitucionContrato.TipoEntidadInstitucionNoEspecificado,
        },
        ResolucionSeps = dto.ResolucionSeps,
        FechaResolucion = FormatearFecha(dto.FechaResolucion),
        CodigoCatastro = dto.CodigoCatastro ?? string.Empty,
        CodigoUafe = dto.CodigoUafe ?? string.Empty,
        FechaUltimaActualizacionUafe = dto.FechaUltimaActualizacionUafe is { } f ? FormatearFecha(f) : string.Empty,
        EstadoJuridico = dto.EstadoJuridico switch
        {
            "ACTIVA" => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionActiva,
            "EN_LIQUIDACION" => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionEnLiquidacion,
            "LIQUIDADA" => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionLiquidada,
            _ => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionNoEspecificado,
        },
        EstadoRegularizacion = dto.EstadoRegularizacion switch
        {
            "CONSTITUCION_EXTRAORDINARIA" => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionConstitucionExtraordinaria,
            "ADECUACION" => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionAdecuacion,
            "REGULARIZADA" => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionRegularizada,
            _ => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionNoEspecificado,
        },
        FechaLimiteRegularizacion = FormatearFecha(dto.FechaLimiteRegularizacion),
        SeguroDepositos = dto.SeguroDepositos,
        Telefono = dto.Telefono,
        CorreoElectronico = dto.CorreoElectronico,
        ReglaSocioGarante = dto.ReglaSocioGarante switch
        {
            "RECHAZAR_BAJA" => ReglaSocioGaranteContrato.ReglaSocioGaranteRechazarBaja,
            "RETENER_AHORRO" => ReglaSocioGaranteContrato.ReglaSocioGaranteRetenerAhorro,
            _ => ReglaSocioGaranteContrato.ReglaSocioGaranteNoEspecificada,
        },
        ExigeAprobacionAsiento = dto.ExigeAprobacionAsiento,
        ExigeTestigoArqueo = dto.ExigeTestigoArqueo,
    };

    private static OficinaDatosContrato MapearOficinaContrato(OficinaDto dto) => new()
    {
        OficinaId = dto.OficinaId.ToString("D"),
        InstitucionId = dto.InstitucionId.ToString("D"),
        ParroquiaId = dto.ParroquiaId,
        CodigoSeps = dto.CodigoSeps,
        Direccion = dto.Direccion,
        Referencia = dto.Referencia ?? string.Empty,
        ExhibeAutorizacion = dto.ExhibeAutorizacion,
    };

    private static VinculoComunDatosContrato MapearVinculoContrato(VinculoComunDto dto) => new()
    {
        VinculoId = dto.VinculoId.ToString("D"),
        InstitucionId = dto.InstitucionId.ToString("D"),
        Tipo = dto.Tipo switch
        {
            "GEOGRAFICO" => TipoVinculoComunContrato.TipoVinculoComunGeografico,
            "GREMIO" => TipoVinculoComunContrato.TipoVinculoComunGremio,
            "INSTITUCION" => TipoVinculoComunContrato.TipoVinculoComunInstitucion,
            "EMPLEADOR" => TipoVinculoComunContrato.TipoVinculoComunEmpleador,
            "FAMILIAR" => TipoVinculoComunContrato.TipoVinculoComunFamiliar,
            "BARRIAL" => TipoVinculoComunContrato.TipoVinculoComunBarrial,
            "COOPERATIVA_NO_AYC" => TipoVinculoComunContrato.TipoVinculoComunCooperativaNoAyc,
            _ => TipoVinculoComunContrato.TipoVinculoComunNoEspecificado,
        },
        EntidadReferencia = dto.EntidadReferencia ?? string.Empty,
        DocumentoLegal = dto.DocumentoLegal,
        VigenteDesde = FormatearFecha(dto.VigenteDesde),
        VigenteHasta = dto.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
    };

    private static string ConvertirTipoEntidadTexto(TipoEntidadInstitucionContrato tipo) => tipo switch
    {
        TipoEntidadInstitucionContrato.TipoEntidadInstitucionComunal => "COMUNAL",
        TipoEntidadInstitucionContrato.TipoEntidadInstitucionAhorro => "AHORRO",
        _ => string.Empty,
    };

    private static string ConvertirEstadoJuridicoTexto(EstadoJuridicoInstitucionContrato estado) => estado switch
    {
        EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionActiva => "ACTIVA",
        EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionEnLiquidacion => "EN_LIQUIDACION",
        EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionLiquidada => "LIQUIDADA",
        _ => string.Empty,
    };

    private static string ConvertirEstadoRegularizacionTexto(EstadoRegularizacionInstitucionContrato estado) => estado switch
    {
        EstadoRegularizacionInstitucionContrato.EstadoRegularizacionConstitucionExtraordinaria => "CONSTITUCION_EXTRAORDINARIA",
        EstadoRegularizacionInstitucionContrato.EstadoRegularizacionAdecuacion => "ADECUACION",
        EstadoRegularizacionInstitucionContrato.EstadoRegularizacionRegularizada => "REGULARIZADA",
        _ => string.Empty,
    };

    private static string ConvertirReglaGaranteTexto(ReglaSocioGaranteContrato regla) => regla switch
    {
        ReglaSocioGaranteContrato.ReglaSocioGaranteRechazarBaja => "RECHAZAR_BAJA",
        ReglaSocioGaranteContrato.ReglaSocioGaranteRetenerAhorro => "RETENER_AHORRO",
        _ => string.Empty,
    };

    private static string ConvertirTipoVinculoTexto(TipoVinculoComunContrato tipo) => tipo switch
    {
        TipoVinculoComunContrato.TipoVinculoComunGeografico => "GEOGRAFICO",
        TipoVinculoComunContrato.TipoVinculoComunGremio => "GREMIO",
        TipoVinculoComunContrato.TipoVinculoComunInstitucion => "INSTITUCION",
        TipoVinculoComunContrato.TipoVinculoComunEmpleador => "EMPLEADOR",
        TipoVinculoComunContrato.TipoVinculoComunFamiliar => "FAMILIAR",
        TipoVinculoComunContrato.TipoVinculoComunBarrial => "BARRIAL",
        TipoVinculoComunContrato.TipoVinculoComunCooperativaNoAyc => "COOPERATIVA_NO_AYC",
        _ => string.Empty,
    };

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

    /// <summary>Carga un catálogo externo con sus valores, homologaciones y ente nuevo si aplica (<c>SCRUM-36 CA-1, CA-3, CA-4</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CargarCatalogoExternoRespuesta> CargarCatalogoExterno(
        CargarCatalogoExternoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId))
        {
            return new CargarCatalogoExternoRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearFecha(request.VigenteDesde, out var vigenteDesde)
            || !TryParsearFechaOpcional(request.FechaVerificacion, out var fechaVerificacion))
        {
            return new CargarCatalogoExternoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas del catálogo deben tener formato AAAA-MM-DD."),
            };
        }

        var valores = new List<ValorCatalogoEntrada>(request.Valores.Count);
        foreach (var v in request.Valores)
        {
            if (!TryParsearFecha(v.VigenteDesde, out var vDesde)
                || !TryParsearFechaOpcional(v.VigenteHasta, out var vHasta))
            {
                return new CargarCatalogoExternoRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas de los valores de catálogo deben tener formato AAAA-MM-DD."),
                };
            }

            valores.Add(new ValorCatalogoEntrada(v.Codigo, v.Descripcion, vDesde, vHasta));
        }

        var homologaciones = new List<HomologacionCodigoEntrada>(request.Homologaciones.Count);
        foreach (var h in request.Homologaciones)
        {
            if (!TryParsearFecha(h.VigenteDesde, out var hDesde)
                || !TryParsearFechaOpcional(h.VigenteHasta, out var hHasta))
            {
                return new CargarCatalogoExternoRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas de las homologaciones deben tener formato AAAA-MM-DD."),
                };
            }

            homologaciones.Add(new HomologacionCodigoEntrada(h.ListaInterna, h.ValorInterno, h.CodigoExterno, hDesde, hHasta));
        }

        var resultado = await servicioCatalogosExternos.CargarCatalogoParaServicio(
            new CargarCatalogoComando(
                comandoId,
                request.EnteCodigo,
                request.EnteNombre,
                request.Numero,
                request.Nombre,
                request.VersionFuente,
                vigenteDesde,
                valores,
                homologaciones,
                string.IsNullOrWhiteSpace(request.ListaVerificacion) ? null : request.ListaVerificacion,
                string.IsNullOrWhiteSpace(request.ValorVerificacion) ? null : request.ValorVerificacion,
                fechaVerificacion),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CargarCatalogoExternoRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        return new CargarCatalogoExternoRespuesta
        {
            Exito = true,
            EnteRegistrado = resultado.Datos.EnteRegistrado,
            Catalogo = MapearCatalogoContrato(resultado.Datos.Catalogo),
            CodigoVerificado = resultado.Datos.CodigoVerificado ?? string.Empty,
        };
    }

    /// <summary>Registra un nivel de jerarquía normativa o política de retención documental (<c>SCRUM-36 Flujo 1a CA-2</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarTablaReferenciaRespuesta> RegistrarTablaReferencia(
        RegistrarTablaReferenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId))
        {
            return new RegistrarTablaReferenciaRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        var tipoTabla = request.TipoTabla switch
        {
            TipoTablaReferenciaContrato.TipoTablaReferenciaJerarquiaNormativa => ServicioMantenerCatalogosExternos.TipoTablaJerarquia,
            TipoTablaReferenciaContrato.TipoTablaReferenciaPoliticaRetencion => ServicioMantenerCatalogosExternos.TipoTablaPoliticaRetencion,
            _ => string.Empty,
        };

        DatosJerarquiaNormativaSolicitud? jerarquia = request.Jerarquia is null
            ? null
            : new DatosJerarquiaNormativaSolicitud(request.Jerarquia.Nivel, request.Jerarquia.Nombre, request.Jerarquia.Ejemplo);

        DatosPoliticaRetencionSolicitud? politica = null;
        if (request.PoliticaRetencion is not null)
        {
            if (!Guid.TryParseExact(request.PoliticaRetencion.ArticuloId, "D", out var articuloId))
            {
                return new RegistrarTablaReferenciaRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-AUD-POLITICA-ARTICULO", "El identificador del artículo normativo no tiene formato UUID."),
                };
            }

            politica = new DatosPoliticaRetencionSolicitud(
                request.PoliticaRetencion.TipoRegistro,
                ConvertirSoporteTexto(request.PoliticaRetencion.Soporte),
                request.PoliticaRetencion.EventoInicio,
                request.PoliticaRetencion.Anios,
                articuloId);
        }

        var resultado = await servicioCatalogosExternos.RegistrarTablaParaServicio(
            new RegistrarTablaComando(comandoId, tipoTabla, jerarquia, politica),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new RegistrarTablaReferenciaRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        var respuesta = new RegistrarTablaReferenciaRespuesta
        {
            Exito = true,
            TipoTabla = request.TipoTabla,
        };

        if (resultado.Datos.Jerarquia is { } j)
        {
            respuesta.Jerarquia = new JerarquiaNormativaDatosContrato
            {
                Nivel = j.Nivel,
                Nombre = j.Nombre,
                Ejemplo = j.Ejemplo,
            };
        }

        if (resultado.Datos.PoliticaRetencion is { } p)
        {
            respuesta.PoliticaRetencion = MapearPoliticaContrato(p);
        }

        return respuesta;
    }

    /// <summary>Traduce un código interno al valor externo vigente a la fecha del hecho (<c>SCRUM-36 N-06</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<TraducirCodigoExternoRespuesta> TraducirCodigoExterno(
        TraducirCodigoExternoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearFecha(request.FechaHecho, out var fechaHecho))
        {
            return new TraducirCodigoExternoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "La fecha del hecho debe tener formato AAAA-MM-DD."),
            };
        }

        Guid? catalogoId = null;
        if (!string.IsNullOrWhiteSpace(request.CatalogoId))
        {
            if (!TryParsearUuid(request.CatalogoId, out var catalogoIdParseado))
            {
                return new TraducirCodigoExternoRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-CMP-CATALOGO-INVALIDO", "El identificador del catálogo externo no tiene formato UUID."),
                };
            }

            catalogoId = catalogoIdParseado;
        }

        var resultado = await servicioCatalogosExternos.TraducirParaServicio(
            new TraducirCodigoConsulta(
                request.ListaInterna,
                request.ValorInterno,
                fechaHecho,
                string.IsNullOrWhiteSpace(request.CatalogoNumero) ? null : request.CatalogoNumero,
                string.IsNullOrWhiteSpace(request.EnteCodigo) ? null : request.EnteCodigo,
                catalogoId),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new TraducirCodigoExternoRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        var d = resultado.Datos;
        return new TraducirCodigoExternoRespuesta
        {
            Exito = true,
            Encontrado = d.Encontrado,
            CatalogoId = d.CatalogoId?.ToString("D") ?? string.Empty,
            CatalogoNumero = d.CatalogoNumero ?? string.Empty,
            ValorId = d.ValorId?.ToString("D") ?? string.Empty,
            CodigoExterno = d.CodigoExterno ?? string.Empty,
            Descripcion = d.Descripcion ?? string.Empty,
        };
    }

    /// <summary>Lista entes reguladores, catálogos externos y tablas de referencia registradas (<c>SCRUM-36</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarCatalogosExternosRespuesta> ListarCatalogosExternos(
        ListarCatalogosExternosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var resultado = await servicioCatalogosExternos.ListarCatalogosParaServicio(
            string.IsNullOrWhiteSpace(request.EnteCodigo) ? null : request.EnteCodigo,
            request.IncluirValores,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ListarCatalogosExternosRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        var respuesta = new ListarCatalogosExternosRespuesta { Exito = true };
        foreach (var e in resultado.Datos.Entes)
        {
            respuesta.Entes.Add(new EnteReguladorDatosContrato
            {
                EnteId = e.EnteId.ToString("D"),
                Codigo = e.Codigo,
                Nombre = e.Nombre,
            });
        }

        foreach (var c in resultado.Datos.Catalogos)
        {
            respuesta.Catalogos.Add(MapearCatalogoContrato(c));
        }

        foreach (var j in resultado.Datos.Jerarquias)
        {
            respuesta.Jerarquias.Add(new JerarquiaNormativaDatosContrato
            {
                Nivel = j.Nivel,
                Nombre = j.Nombre,
                Ejemplo = j.Ejemplo,
            });
        }

        foreach (var p in resultado.Datos.PoliticasRetencion)
        {
            respuesta.PoliticasRetencion.Add(MapearPoliticaContrato(p));
        }

        return respuesta;
    }

    private static Error MapearErrorCatalogos<T>(RespuestaServicioCatalogos<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-DAT-000",
        Mensaje = respuesta.MensajeError ?? "No se pudo completar la operación sobre catálogos externos.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static CatalogoExternoDatosContrato MapearCatalogoContrato(CatalogoExternoDto dto)
    {
        var contrato = new CatalogoExternoDatosContrato
        {
            CatalogoId = dto.CatalogoId.ToString("D"),
            EnteId = dto.EnteId.ToString("D"),
            EnteCodigo = dto.EnteCodigo,
            EnteNombre = dto.EnteNombre,
            Numero = dto.Numero,
            Nombre = dto.Nombre,
            VersionFuente = dto.VersionFuente,
            VigenteDesde = FormatearFecha(dto.VigenteDesde),
        };

        foreach (var v in dto.Valores)
        {
            contrato.Valores.Add(new ValorCatalogoDatosContrato
            {
                ValorId = v.ValorId.ToString("D"),
                CatalogoId = v.CatalogoId.ToString("D"),
                Codigo = v.Codigo,
                Descripcion = v.Descripcion,
                VigenteDesde = FormatearFecha(v.VigenteDesde),
                VigenteHasta = v.VigenteHasta is { } vh ? FormatearFecha(vh) : string.Empty,
            });
        }

        foreach (var h in dto.Homologaciones)
        {
            contrato.Homologaciones.Add(new HomologacionCodigoDatosContrato
            {
                HomologacionId = h.HomologacionId.ToString("D"),
                ListaInterna = h.ListaInterna,
                ValorInterno = h.ValorInterno,
                ValorId = h.ValorId.ToString("D"),
                CodigoExterno = h.CodigoExterno,
                VigenteDesde = FormatearFecha(h.VigenteDesde),
                VigenteHasta = h.VigenteHasta is { } hh ? FormatearFecha(hh) : string.Empty,
            });
        }

        return contrato;
    }

    private static PoliticaRetencionDatosContrato MapearPoliticaContrato(PoliticaRetencionDto dto) => new()
    {
        PoliticaRetencionId = dto.PoliticaRetencionId.ToString("D"),
        TipoRegistro = dto.TipoRegistro,
        Soporte = dto.Soporte switch
        {
            "FISICO" => SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico,
            "DIGITAL" => SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital,
            _ => SoportePoliticaRetencionContrato.SoportePoliticaRetencionNoEspecificado,
        },
        EventoInicio = dto.EventoInicio,
        Anios = dto.Anios,
        ArticuloId = dto.ArticuloId.ToString("D"),
    };

    private static string ConvertirSoporteTexto(SoportePoliticaRetencionContrato soporte) => soporte switch
    {
        SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico => "FISICO",
        SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital => "DIGITAL",
        _ => string.Empty,
    };

    /// <summary>Configura cajas, fondos y tipos de transacción vigentes (<c>SCRUM-35 CA-1, CA-2</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConfigurarCajasYTiposTransaccionRespuesta> ConfigurarCajasYTiposTransaccion(
        ConfigurarCajasYTiposTransaccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryMapearCajasEntrada(request.Cajas, out var cajas, out var errorCaja))
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = errorCaja };
        }

        if (!TryMapearTiposEntrada(request.TiposTransaccion, out var tipos, out var errorTipo))
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = errorTipo };
        }

        var resultado = await servicioConfigurarCajasYTipos.ConfigurarCajasParaServicio(
            new ConfigurarCajasYTiposComando(comandoId, cajas, tipos),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = MapearErrorCajasYTipos(resultado) };
        }

        var respuesta = new ConfigurarCajasYTiposTransaccionRespuesta { Exito = true };
        respuesta.Cajas.AddRange(resultado.Datos.Cajas.Select(MapearCajaContrato));
        respuesta.TiposTransaccion.AddRange(resultado.Datos.TiposTransaccion.Select(MapearTipoTransaccionContrato));
        return respuesta;
    }

    /// <summary>Lista las cajas y tipos de transacción vigentes, opcionalmente filtrados (<c>SCRUM-35</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarCajasYTiposTransaccionRespuesta> ListarCajasYTiposTransaccion(
        ListarCajasYTiposTransaccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        Guid? oficinaId = null;
        if (!string.IsNullOrWhiteSpace(request.OficinaId))
        {
            if (!TryParsearUuid(request.OficinaId, out var oficinaParseada))
            {
                return new ListarCajasYTiposTransaccionRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-TES-CAJA-OFICINA-INVALIDA", "El identificador de la oficina no tiene formato UUID válido."),
                };
            }

            oficinaId = oficinaParseada;
        }

        var resultado = await servicioConfigurarCajasYTipos.ListarCajasYTiposParaServicio(
            new ListarCajasYTiposConsulta(oficinaId, request.SoloPermitidosNorma),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ListarCajasYTiposTransaccionRespuesta { Exito = false, Error = MapearErrorCajasYTipos(resultado) };
        }

        var respuesta = new ListarCajasYTiposTransaccionRespuesta { Exito = true };
        respuesta.Cajas.AddRange(resultado.Datos.Cajas.Select(MapearCajaContrato));
        respuesta.TiposTransaccion.AddRange(resultado.Datos.TiposTransaccion.Select(MapearTipoTransaccionContrato));
        return respuesta;
    }

    private static bool TryMapearCajasEntrada(
        RepeatedField<CajaEntradaContrato> contratos,
        out List<CajaEntrada> cajas,
        out Error? error)
    {
        cajas = new List<CajaEntrada>(contratos.Count);
        foreach (var c in contratos)
        {
            Guid? cajaId = null;
            if (!string.IsNullOrWhiteSpace(c.CajaId))
            {
                if (!TryParsearUuid(c.CajaId, out var cajaParseada))
                {
                    error = CrearErrorFuncional("E-TES-CAJA-ID-INVALIDO", "El identificador de la caja no tiene formato UUID válido.");
                    return false;
                }

                cajaId = cajaParseada;
            }

            if (!TryParsearUuid(c.OficinaId, out var oficinaId))
            {
                error = CrearErrorFuncional("E-TES-CAJA-OFICINA-INVALIDA", "El identificador de la oficina de la caja no tiene formato UUID válido.");
                return false;
            }

            cajas.Add(new CajaEntrada(
                cajaId,
                oficinaId,
                ConvertirTipoCajaTexto(c.Tipo),
                c.LimiteEfectivo?.Centavos ?? 0));
        }

        error = null;
        return true;
    }

    private static bool TryMapearTiposEntrada(
        RepeatedField<TipoTransaccionEntradaContrato> contratos,
        out List<TipoTransaccionEntrada> tipos,
        out Error? error)
    {
        tipos = new List<TipoTransaccionEntrada>(contratos.Count);
        foreach (var t in contratos)
        {
            Guid? tipoId = null;
            if (!string.IsNullOrWhiteSpace(t.TipoId))
            {
                if (!TryParsearUuid(t.TipoId, out var tipoParseado))
                {
                    error = CrearErrorFuncional("E-TES-TIPO-ID-INVALIDO", "El identificador del tipo de transacción no tiene formato UUID válido.");
                    return false;
                }

                tipoId = tipoParseado;
            }

            tipos.Add(new TipoTransaccionEntrada(
                tipoId,
                t.Codigo,
                ConvertirModuloTransaccionTexto(t.Modulo),
                ConvertirNaturalezaTransaccionTexto(t.Naturaleza),
                t.AfectaEfectivo,
                t.PermitidaNorma,
                t.RequiereDobleFirma,
                t.MontoDobleFirma?.Centavos ?? 0));
        }

        error = null;
        return true;
    }

    private static Error MapearErrorCajasYTipos<T>(RespuestaServicioCajasYTipos<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-DAT-000",
        Mensaje = respuesta.MensajeError ?? "No se pudo completar la configuración de cajas y tipos de transacción.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static CajaDatosContrato MapearCajaContrato(CajaDto dto) => new()
    {
        CajaId = dto.CajaId.ToString("D"),
        OficinaId = dto.OficinaId.ToString("D"),
        Tipo = dto.Tipo switch
        {
            "VENTANILLA" => TipoCajaContrato.TipoCajaVentanilla,
            "FONDO" => TipoCajaContrato.TipoCajaFondo,
            _ => TipoCajaContrato.TipoCajaNoEspecificado,
        },
        LimiteEfectivo = new SICAFIN.Contratos.Comun.Dinero { Centavos = dto.LimiteEfectivoCentavos },
    };

    private static TipoTransaccionDatosContrato MapearTipoTransaccionContrato(TipoTransaccionDto dto) => new()
    {
        TipoId = dto.TipoId.ToString("D"),
        Codigo = dto.Codigo,
        Modulo = dto.Modulo switch
        {
            "AHO" => ModuloTransaccionContrato.ModuloTransaccionAho,
            "CRE" => ModuloTransaccionContrato.ModuloTransaccionCre,
            "PER" => ModuloTransaccionContrato.ModuloTransaccionPer,
            "TES" => ModuloTransaccionContrato.ModuloTransaccionTes,
            "CON" => ModuloTransaccionContrato.ModuloTransaccionCon,
            _ => ModuloTransaccionContrato.ModuloTransaccionNoEspecificado,
        },
        Naturaleza = dto.Naturaleza switch
        {
            "I" => NaturalezaTransaccionContrato.NaturalezaTransaccionIngreso,
            "E" => NaturalezaTransaccionContrato.NaturalezaTransaccionEgreso,
            _ => NaturalezaTransaccionContrato.NaturalezaTransaccionNoEspecificada,
        },
        AfectaEfectivo = dto.AfectaEfectivo,
        PermitidaNorma = dto.PermitidaNorma,
        RequiereDobleFirma = dto.RequiereDobleFirma,
        MontoDobleFirma = new SICAFIN.Contratos.Comun.Dinero { Centavos = dto.MontoDobleFirmaCentavos },
    };

    private static string ConvertirTipoCajaTexto(TipoCajaContrato tipo) => tipo switch
    {
        TipoCajaContrato.TipoCajaVentanilla => "VENTANILLA",
        TipoCajaContrato.TipoCajaFondo => "FONDO",
        _ => string.Empty,
    };

    private static string ConvertirModuloTransaccionTexto(ModuloTransaccionContrato modulo) => modulo switch
    {
        ModuloTransaccionContrato.ModuloTransaccionAho => "AHO",
        ModuloTransaccionContrato.ModuloTransaccionCre => "CRE",
        ModuloTransaccionContrato.ModuloTransaccionPer => "PER",
        ModuloTransaccionContrato.ModuloTransaccionTes => "TES",
        ModuloTransaccionContrato.ModuloTransaccionCon => "CON",
        _ => string.Empty,
    };

    private static string ConvertirNaturalezaTransaccionTexto(NaturalezaTransaccionContrato naturaleza) => naturaleza switch
    {
        NaturalezaTransaccionContrato.NaturalezaTransaccionIngreso => "I",
        NaturalezaTransaccionContrato.NaturalezaTransaccionEgreso => "E",
        _ => string.Empty,
    };
}
