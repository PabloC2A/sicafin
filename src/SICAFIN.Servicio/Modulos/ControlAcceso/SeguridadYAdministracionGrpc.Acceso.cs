using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    private const string CodigoCredenciales = "E-SEG-CREDENCIALES";
    private const string MensajeCredencialesUniforme =
        "No se pudo iniciar sesión. Verifique sus credenciales. Si el problema persiste, contacte al administrador.";

    /// <summary>Inicia sesión sin token previo (<c>[AllowAnonymous]</c>).</summary>
    [AllowAnonymous]
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaAutenticacion)]
    public override async Task<IniciarSesionRespuesta> IniciarSesion(
        IniciarSesionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuidEstricto(request.ComandoId?.Valor, out var comandoId))
        {
            return new IniciarSesionRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        var ip = ResolverIpCliente(request.Ip, context);
        var resultado = await servicioIniciarSesion.IniciarSesionParaServicio(
            new IniciarSesionComando(comandoId, request.NombreUsuario, request.Contrasenia, ip, request.Dispositivo),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Sesion is null)
        {
            return ConstruirFalloInicioSesion(request.NombreUsuario, ip, resultado);
        }

        return ConstruirRespuestaInicioSesion(resultado.Sesion);
    }

    /// <summary>Marca en el servidor la sesión autenticada actual como bloqueada por inactividad.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override Task<BloquearSesionRespuesta> BloquearSesion(
        BloquearSesionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (servicioDesbloquearSesion is null)
        {
            return Task.FromResult(new BloquearSesionRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = "E-SEG-DESBLOQUEO-SERVICIO",
                    Mensaje = "Bloqueo de sesión no disponible.",
                    Tipo = TipoError.Tecnico,
                },
            });
        }

        var resultado = servicioDesbloquearSesion.Bloquear();
        return Task.FromResult(new BloquearSesionRespuesta
        {
            Exito = resultado.Exito,
            Error = resultado.Error is { } error
                ? CrearError(error.Codigo, error.Mensaje, error.EsTecnico,
                    error.Codigo, error.Mensaje)
                : null,
        });
    }

    /// <summary>Revalida la contraseña y rota el token de la sesión vigente.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaAutenticacion)]
    public override async Task<DesbloquearSesionRespuesta> DesbloquearSesion(
        DesbloquearSesionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (servicioDesbloquearSesion is null)
        {
            return new DesbloquearSesionRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = "E-SEG-DESBLOQUEO-SERVICIO",
                    Mensaje = "Desbloqueo de sesión no disponible.",
                    Tipo = TipoError.Tecnico,
                },
            };
        }

        var servicio = servicioDesbloquearSesion;
        var resultado = await servicio.Desbloquear(request.Clave, context.CancellationToken).ConfigureAwait(false);
        if (!resultado.Exito)
        {
            LogDesbloqueoSesionRechazado(logger, resultado.Error?.Codigo ?? CodigoCredenciales);
        }

        return new DesbloquearSesionRespuesta
        {
            Exito = resultado.Exito,
            IntentosRestantes = 0,
            NuevoToken = resultado.NuevoToken ?? string.Empty,
            Error = resultado.Error is { } error
                ? CrearError(error.Codigo, error.Mensaje, error.EsTecnico,
                    CodigoCredenciales, MensajeCredencialesUniforme)
                : null,
        };
    }

    /// <summary>Revoca de inmediato la sesión humana autenticada en curso.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CerrarSesionRespuesta> CerrarSesion(
        CerrarSesionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var sesionId = SICAFIN.Servicio.Sesion.SesionActual.ObtenerSesionSql();
        if (sesionId is not { } id || id == Guid.Empty)
        {
            return new CerrarSesionRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SEG-SESION", "No existe una sesión autenticada activa para cerrar."),
            };
        }

        var cerrada = await validadorSesion
            .CerrarSesionActivaAsync(id, context.CancellationToken)
            .ConfigureAwait(false);

        return cerrada
            ? new CerrarSesionRespuesta { Exito = true }
            : new CerrarSesionRespuesta
            {
                Exito = false,
                Error = CrearError(
                    "E-SEG-CIERRE-SESION",
                    "No se pudo registrar el cierre de la sesión.",
                    esTecnico: true,
                    "E-SEG-CIERRE-SESION",
                    "No se pudo registrar el cierre de la sesión."),
            };
    }

    /// <summary>Desbloquea un usuario bloqueado o registra su baja definitiva.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<GestionarAccesoUsuarioRespuesta> GestionarAccesoUsuario(
        GestionarAccesoUsuarioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoAcceso(request, out var comando, out var errorEntrada))
        {
            return new GestionarAccesoUsuarioRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioDesbloquearODarDeBaja.GestionarAccesoParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new GestionarAccesoUsuarioRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        return MapearGestionAccesoRespuesta(resultado.Datos);
    }

    private static string ResolverIpCliente(string? ipSolicitada, ServerCallContext context)
    {
        var ipRemota = context.GetHttpContext().Connection.RemoteIpAddress;
        if (ipRemota is not null)
        {
            return (ipRemota.IsIPv4MappedToIPv6 ? ipRemota.MapToIPv4() : ipRemota).ToString();
        }

        return string.IsNullOrWhiteSpace(ipSolicitada) ? "local" : ipSolicitada;
    }

    private IniciarSesionRespuesta ConstruirFalloInicioSesion(
        string? nombreUsuario,
        string ip,
        RespuestaIniciarSesion resultado)
    {
        if (DebeProyectarseComoCredenciales(resultado))
        {
            LogInicioSesionRechazado(
                logger,
                ModuloComun.SanitizarDetalle(nombreUsuario),
                ip,
                resultado.CodigoError ?? CodigoCredenciales);

            return new IniciarSesionRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional(CodigoCredenciales, MensajeCredencialesUniforme),
            };
        }

        return new IniciarSesionRespuesta
        {
            Exito = false,
            Error = CrearError(
                resultado.CodigoError,
                resultado.MensajeError,
                resultado.EsErrorTecnico,
                CodigoCredenciales,
                "No se pudo iniciar sesión."),
        };
    }

    private IniciarSesionRespuesta ConstruirRespuestaInicioSesion(SesionIniciada sesion)
    {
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
            InicioUtc = FormatearFechaHoraUtc(sesion.InicioUtc),
        };
        respuesta.Roles.AddRange(sesion.Roles);
        respuesta.Permisos.AddRange(sesion.Permisos);
        respuesta.Capacidades.AddRange(sesion.Capacidades);
        return respuesta;
    }

    private static bool TryConstruirComandoAcceso(
        GestionarAccesoUsuarioSolicitud request,
        out GestionarAccesoUsuarioComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        if (!TryParsearUuid(request.UsuarioId, out var usuarioId))
        {
            error = CrearErrorFuncional("E-SEG-USUARIO-OBLIGATORIO", "El identificador del usuario debe ser un UUID válido.");
            return false;
        }

        if (!TryConvertirAccionAcceso(request.Accion, out var accion))
        {
            error = CrearErrorFuncional("E-SEG-ACCION-INVALIDA", "La acción de acceso solicitada no es válida.");
            return false;
        }

        if (!TryParsearFechaOpcional(request.FechaBaja, out var fechaBaja))
        {
            error = CrearErrorFuncional("E-SEG-FECHA-BAJA-INVALIDA", "La fecha de baja debe usar el formato yyyy-MM-dd.");
            return false;
        }

        comando = new GestionarAccesoUsuarioComando(comandoId, usuarioId, accion, fechaBaja);
        error = null;
        return true;
    }

    private static bool TryConvertirAccionAcceso(
        AccionAccesoUsuarioContrato contrato,
        out AccionAccesoUsuario accion)
    {
        switch (contrato)
        {
            case AccionAccesoUsuarioContrato.AccionAccesoUsuarioDesbloquear:
                accion = AccionAccesoUsuario.Desbloquear;
                return true;
            case AccionAccesoUsuarioContrato.AccionAccesoUsuarioDarDeBaja:
                accion = AccionAccesoUsuario.DarDeBaja;
                return true;
            default:
                accion = default;
                return false;
        }
    }

    private static GestionarAccesoUsuarioRespuesta MapearGestionAccesoRespuesta(AccesoUsuarioGestionadoDto datos) => new()
    {
        Exito = true,
        UsuarioId = datos.UsuarioId.ToString("D"),
        NombreUsuario = datos.NombreUsuario,
        Estado = datos.Estado,
        FechaBaja = FormatearFechaOpcional(datos.FechaBaja),
        RequiereCambioClave = datos.RequiereCambioClave,
        IntentosFallidosActuales = datos.IntentosFallidosActuales,
        RolesCerrados = datos.RolesCerrados,
        SesionesCerradas = datos.SesionesCerradas,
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

    [LoggerMessage(
        EventId = 1005,
        Level = LogLevel.Warning,
        Message = "Desbloqueo de sesión rechazado por {CodigoInterno}.")]
    private static partial void LogDesbloqueoSesionRechazado(
        ILogger logger,
        string codigoInterno);
}
