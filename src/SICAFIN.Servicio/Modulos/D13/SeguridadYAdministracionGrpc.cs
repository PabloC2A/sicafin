using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.D13;

/// <summary>
/// Adaptador gRPC del módulo D13 Seguridad y administración (<c>SCRUM-31</c>); delega toda la
/// lógica de negocio en <see cref="ServicioIniciarSesion"/> y registra la actividad inicial de la
/// sesión abierta en <see cref="ValidadorSesion"/>.
/// </summary>
public sealed partial class SeguridadYAdministracionGrpc(
    ServicioIniciarSesion servicioIniciarSesion,
    ValidadorSesion validadorSesion,
    ILogger<SeguridadYAdministracionGrpc> logger) : ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionBase
{
    private const string CodigoCredenciales = "E-SEG-CREDENCIALES";
    private const string MensajeCredencialesUniforme =
        "No se pudo iniciar sesión. Verifique sus credenciales. Si el problema persiste, contacte al administrador.";

    /// <summary>Inicia sesión sin token previo (<c>[AllowAnonymous]</c>, CA-1).</summary>
    [AllowAnonymous]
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
