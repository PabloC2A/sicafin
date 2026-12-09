using Google.Protobuf.Collections;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    /// <summary>Crea un usuario activo con clave inicial Argon2id y roles compatibles (SCRUM-32 CA-1).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CrearUsuarioRespuesta> CrearUsuario(
        CrearUsuarioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoCrearUsuario(request, out var comando, out var errorEntrada))
        {
            return new CrearUsuarioRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioAdministrarUsuariosYRoles.CrearUsuarioParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CrearUsuarioRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        return MapearCrearUsuarioRespuesta(resultado.Datos);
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

        return new AsignarRolRespuesta { Exito = true, Asignacion = MapearAsignacion(resultado.Datos) };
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

        return new RetirarRolRespuesta { Exito = true, Asignacion = MapearAsignacion(resultado.Datos) };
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

        if (!TryParsearRolesIncompatibles(request.RolesIncompatiblesId, out var incompatibles, out var errorIncompatibles))
        {
            return new CrearRolRespuesta { Exito = false, Error = errorIncompatibles };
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

        return MapearCrearRolRespuesta(resultado.Datos);
    }

    /// <summary>Registra la suplencia temporal del Representante Legal asumiendo Oficial de Cumplimiento (SCRUM-32 CA-7..CA-13).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarSuplenciaRespuesta> RegistrarSuplencia(
        RegistrarSuplenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoSuplencia(request, out var comando, out var errorEntrada))
        {
            return new RegistrarSuplenciaRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioAdministrarUsuariosYRoles.RegistrarSuplenciaParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new RegistrarSuplenciaRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        return MapearRegistrarSuplenciaRespuesta(resultado.Datos);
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

        var nuevoEstadoTexto = ConvertirEstadoSuplenciaTexto(request.NuevoEstado);
        var resultado = await servicioAdministrarUsuariosYRoles.CerrarSuplenciaParaServicio(
            new CerrarSuplenciaComando(comandoId, suplenciaRolId, nuevoEstadoTexto, fechaCierre),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CerrarSuplenciaRespuesta { Exito = false, Error = MapearError(resultado) };
        }

        return MapearCerrarSuplenciaRespuesta(resultado.Datos);
    }

    private static bool TryConstruirComandoCrearUsuario(
        CrearUsuarioSolicitud request,
        out CrearUsuarioComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        if (!TryParsearUuid(request.PersonaId, out var personaId))
        {
            error = CrearErrorFuncional("E-AUD-010", "El identificador de persona no tiene formato UUID válido.");
            return false;
        }

        if (!TryParsearFechaOpcional(request.FechaAlta, out var fechaAlta))
        {
            error = CrearErrorFuncional("E-AUD-010", "La fecha de alta debe usar el formato yyyy-MM-dd.");
            return false;
        }

        if (!TryParsearRolesSolicitados(request.Roles, out var rolesSolicitados, out error))
        {
            return false;
        }

        comando = new CrearUsuarioComando(
            comandoId,
            personaId,
            request.NombreUsuario,
            request.ContraseniaInicial,
            request.SegundoFactorActivo,
            fechaAlta,
            rolesSolicitados);
        return true;
    }

    private static bool TryParsearRolesSolicitados(
        RepeatedField<AsignacionRolSolicitudItem> contratos,
        out List<AsignacionRolSolicitada> roles,
        out Error? error)
    {
        roles = new List<AsignacionRolSolicitada>(contratos.Count);
        foreach (var item in contratos)
        {
            if (!TryParsearUuid(item.RolId, out var rolId) || !TryParsearFecha(item.Desde, out var desde))
            {
                error = CrearErrorFuncional("E-AUD-014", "Cada rol inicial requiere identificador UUID y fecha desde yyyy-MM-dd.");
                return false;
            }

            if (!TryParsearFechaOpcional(item.Hasta, out var hasta))
            {
                error = CrearErrorFuncional("E-AUD-014", "La fecha hasta del rol debe usar el formato yyyy-MM-dd.");
                return false;
            }

            roles.Add(new AsignacionRolSolicitada(rolId, desde, hasta));
        }

        error = null;
        return true;
    }

    private static bool TryParsearRolesIncompatibles(
        RepeatedField<string> textosId,
        out List<Guid> incompatibles,
        out Error? error)
    {
        incompatibles = new List<Guid>(textosId.Count);
        foreach (var textoId in textosId)
        {
            if (!TryParsearUuid(textoId, out var incompatibleId))
            {
                error = CrearErrorFuncional("E-AUD-019", "Todos los roles incompatibles deben tener formato UUID válido.");
                return false;
            }

            incompatibles.Add(incompatibleId);
        }

        error = null;
        return true;
    }

    private static bool TryConstruirComandoSuplencia(
        RegistrarSuplenciaSolicitud request,
        out RegistrarSuplenciaComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        if (!TryParsearUuid(request.UsuarioSuplenteId, out var usuarioSuplenteId)
            || !TryParsearUuid(request.RolTitularId, out var rolTitularId)
            || !TryParsearUuid(request.RolSuplidoId, out var rolSuplidoId))
        {
            error = CrearErrorFuncional("E-AUD-017", "Los identificadores de suplente, rol titular y rol suplido deben ser UUID válidos.");
            return false;
        }

        if (!TryParsearUuidOpcional(
            request.ResolucionOrganoControlId,
            "E-AUD-017",
            "La resolución del órgano de control no tiene formato UUID válido.",
            out var resolucionId,
            out error))
        {
            return false;
        }

        if (!TryParsearFecha(request.Desde, out var desde) || !TryParsearFecha(request.Hasta, out var hasta))
        {
            error = CrearErrorFuncional("E-AUD-016", "Las fechas de inicio y fin de suplencia son obligatorias en formato yyyy-MM-dd.");
            return false;
        }

        comando = new RegistrarSuplenciaComando(
            comandoId,
            usuarioSuplenteId,
            rolTitularId,
            rolSuplidoId,
            resolucionId,
            desde,
            hasta,
            request.Motivo,
            request.OmitirAsignacionRol);
        return true;
    }

    private static CrearUsuarioRespuesta MapearCrearUsuarioRespuesta(UsuarioCreadoDto datos)
    {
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

    private static CrearRolRespuesta MapearCrearRolRespuesta(RolCreadoDto datos)
    {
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

    private static RegistrarSuplenciaRespuesta MapearRegistrarSuplenciaRespuesta(SuplenciaRegistradaDto datos) => new()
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

    private static CerrarSuplenciaRespuesta MapearCerrarSuplenciaRespuesta(SuplenciaCerradaDto datos) => new()
    {
        Exito = true,
        SuplenciaRolId = datos.SuplenciaRolId.ToString("D"),
        Estado = ParsearEstadoContrato(datos.Estado),
        FechaCierre = FormatearFecha(datos.FechaCierre),
        RolSuplidoHasta = FormatearFechaOpcional(datos.RolSuplidoHasta),
    };

    private static Error MapearError<T>(RespuestaAplicacion<T> respuesta) => CrearError(
        respuesta.Error?.Codigo,
        respuesta.Error?.Mensaje,
        respuesta.Error?.EsTecnico ?? false,
        CodigoErrorPorDefecto,
        "No se pudo completar la operación solicitada.");

    private static AsignacionRolResultado MapearAsignacion(AsignacionRolDto asignacion) => new()
    {
        UsuarioId = asignacion.UsuarioId.ToString("D"),
        RolId = asignacion.RolId.ToString("D"),
        Desde = FormatearFecha(asignacion.Desde),
        Hasta = FormatearFechaOpcional(asignacion.Hasta),
        AsignadoPor = asignacion.AsignadoPor.ToString("D"),
    };

    private static string ConvertirEstadoSuplenciaTexto(EstadoSuplenciaRol estado) => estado switch
    {
        EstadoSuplenciaRol.Finalizada => "FINALIZADA",
        EstadoSuplenciaRol.Revocada => "REVOCADA",
        _ => string.Empty,
    };

    private static EstadoSuplenciaRol ParsearEstadoContrato(string estado) => estado switch
    {
        "VIGENTE" => EstadoSuplenciaRol.Vigente,
        "FINALIZADA" => EstadoSuplenciaRol.Finalizada,
        "REVOCADA" => EstadoSuplenciaRol.Revocada,
        _ => EstadoSuplenciaRol.NoEspecificado,
    };
}
