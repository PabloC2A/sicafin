using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.GestionDocumental;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

/// <summary>
/// Adaptador gRPC del módulo Seguridad y administración (
/// ); delega toda la lógica
/// de negocio en los servicios de aplicación y mantiene el límite de tasa diferenciado entre autenticación
/// anónima y administración autenticada.
/// </summary>
public sealed partial class SeguridadYAdministracionGrpc(
    ServicioIniciarSesion servicioIniciarSesion,
    ServicioAdministrarUsuariosYRoles servicioAdministrarUsuariosYRoles,
    ServicioDesbloquearODarDeBajaAUnUsuario servicioDesbloquearODarDeBaja,
    ServicioConfigurarInstitucionYOficinas servicioConfigurarInstitucion,
    ServicioMantenerCatalogosExternos servicioCatalogosExternos,
    ServicioConfigurarCajasYTiposDeTransaccion servicioConfigurarCajasYTipos,
    ValidadorSesion validadorSesion,
    ILogger<SeguridadYAdministracionGrpc> logger,
    ConsultaSql? consultas = null,
    ServicioMantenerDivisionTerritorialYTiposDeRelacion? servicioDivisionTerritorialYTipos = null,
    ServicioAtenderDerechosDelTitular? servicioDerechosTitular = null,
    ServicioGestionarIncidenteDeSeguridad? servicioIncidenteSeguridad = null,
    ServicioConfigurarCapacidadesInstitucionales? servicioCapacidades = null,
    ServicioAutorizacionesExternas? servicioAutorizacionesExternas = null,
    ServicioHistorialAuditoria? servicioHistorialAuditoria = null,
    ServicioParametrosInstitucionales? servicioParametrosInstitucionales = null,
    ServicioPoliticasYDocumentosFinancieros? servicioPoliticasYDocumentos = null,
    ServicioDesbloquearSesion? servicioDesbloquearSesion = null,
    ServicioListarEvidenciasIncidente? servicioListadoEvidencias = null)
    : ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionBase
{
    private const string CodigoErrorPorDefecto = "E-DAT-000";

    private static bool TryParsearUuid(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto, "D", out valor) && valor != Guid.Empty;

    private static bool TryParsearUuidEstricto(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto, "D", out valor);

    private static bool TryParsearUuidOpcional(
        string? texto,
        string codigoError,
        string mensajeError,
        out Guid? valor,
        out Error? error)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            error = null;
            return true;
        }

        if (TryParsearUuid(texto, out var parseado))
        {
            valor = parseado;
            error = null;
            return true;
        }

        valor = null;
        error = CrearErrorFuncional(codigoError, mensajeError);
        return false;
    }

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

    private static string FormatearFechaOpcional(DateOnly? fecha) =>
        fecha is { } valor ? FormatearFecha(valor) : string.Empty;

    private static string FormatearFechaHoraUtc(DateTimeOffset fechaUtc) =>
        fechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private static string? NormalizarTextoOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto;

    private static Error ErrorComandoId() =>
        CrearErrorFuncional("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.");

    private static Error CrearErrorFuncional(string codigo, string mensaje) => new()
    {
        Codigo = codigo,
        Mensaje = mensaje,
        Tipo = TipoError.Funcional,
    };

    private static Error CrearError(
        string? codigo,
        string? mensaje,
        bool esTecnico,
        string codigoPorDefecto,
        string mensajePorDefecto) => new()
        {
            Codigo = codigo ?? codigoPorDefecto,
            Mensaje = mensaje ?? mensajePorDefecto,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };

    /// <summary>
    /// Registra o actualiza una provincia, cantón, parroquia o tipo de relación entre personas
    ///
    /// </summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<MantenerDivisionTerritorialYTiposRelacionRespuesta> MantenerDivisionTerritorialYTiposRelacion(
        MantenerDivisionTerritorialYTiposRelacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioDivisionTerritorial();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        if (!TryTraducirElementoTerritorio(request, out var elemento, out var errorEntrada))
        {
            return new MantenerDivisionTerritorialYTiposRelacionRespuesta { Exito = false, Error = errorEntrada };
        }

        var respuesta = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(comandoId, elemento),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new MantenerDivisionTerritorialYTiposRelacionRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return MapearMantenerTerritorioRespuesta(respuesta.Datos);
    }

    /// <summary>
    /// Lista las provincias, cantones, parroquias y tipos de relación vigentes.
    /// </summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarDivisionTerritorialYTiposRelacionRespuesta> ListarDivisionTerritorialYTiposRelacion(
        ListarDivisionTerritorialYTiposRelacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioDivisionTerritorial();
        var respuesta = await servicio.ConsultarDivisionTerritorialYTiposParaServicio(
            NormalizarTextoOpcional(request.ProvinciaId),
            NormalizarTextoOpcional(request.CantonId),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ListarDivisionTerritorialYTiposRelacionRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        var salida = new ListarDivisionTerritorialYTiposRelacionRespuesta { Exito = true };
        salida.Provincias.AddRange(respuesta.Datos.Provincias.Select(MapearProvinciaContrato));
        salida.Cantones.AddRange(respuesta.Datos.Cantones.Select(MapearCantonContrato));
        salida.Parroquias.AddRange(respuesta.Datos.Parroquias.Select(MapearParroquiaContrato));
        salida.TiposRelacion.AddRange(respuesta.Datos.TiposRelacion.Select(MapearTipoRelacionContrato));
        return salida;
    }

    private ServicioMantenerDivisionTerritorialYTiposDeRelacion ResolverServicioDivisionTerritorial() =>
        servicioDivisionTerritorialYTipos ?? throw new InvalidOperationException(
            "El servicio ServicioMantenerDivisionTerritorialYTiposDeRelacion no está configurado en SeguridadYAdministracionGrpc.");

    private static bool TryTraducirElementoTerritorio(
        MantenerDivisionTerritorialYTiposRelacionSolicitud request,
        out ElementoTerritorioORelacion? elemento,
        out Error? error)
    {
        error = null;
        switch (request.ElementoCase)
        {
            case MantenerDivisionTerritorialYTiposRelacionSolicitud.ElementoOneofCase.Provincia:
                elemento = new ProvinciaEntrada(request.Provincia.ProvinciaId, request.Provincia.Nombre);
                return true;
            case MantenerDivisionTerritorialYTiposRelacionSolicitud.ElementoOneofCase.Canton:
                elemento = new CantonEntrada(
                    request.Canton.CantonId,
                    request.Canton.ProvinciaId,
                    request.Canton.Nombre);
                return true;
            case MantenerDivisionTerritorialYTiposRelacionSolicitud.ElementoOneofCase.Parroquia:
                elemento = new ParroquiaEntrada(
                    request.Parroquia.ParroquiaId,
                    request.Parroquia.CantonId,
                    request.Parroquia.Nombre,
                    ConvertirTipoParroquiaTexto(request.Parroquia.Tipo));
                return true;
            case MantenerDivisionTerritorialYTiposRelacionSolicitud.ElementoOneofCase.TipoRelacion:
                Guid? tipoRelacionId = null;
                if (!string.IsNullOrWhiteSpace(request.TipoRelacion.TipoRelacionId))
                {
                    if (!TryParsearUuid(request.TipoRelacion.TipoRelacionId, out var parseado))
                    {
                        elemento = null;
                        error = CrearErrorFuncional(
                            "E-PER-TIPO-RELACION-ID",
                            "El identificador del tipo de relación no es válido.");
                        return false;
                    }

                    tipoRelacionId = parseado;
                }

                elemento = new TipoRelacionEntrada(
                    tipoRelacionId,
                    request.TipoRelacion.Codigo,
                    request.TipoRelacion.GradoMaximo);
                return true;
            default:
                elemento = null;
                return true;
        }
    }

    private static string ConvertirTipoParroquiaTexto(TipoParroquiaContrato tipo) => tipo switch
    {
        TipoParroquiaContrato.TipoParroquiaUrbana => "URBANA",
        TipoParroquiaContrato.TipoParroquiaRural => "RURAL",
        _ => string.Empty,
    };

    private static MantenerDivisionTerritorialYTiposRelacionRespuesta MapearMantenerTerritorioRespuesta(
        ElementoCatalogoRegistradoDto dto)
    {
        var respuesta = new MantenerDivisionTerritorialYTiposRelacionRespuesta
        {
            Exito = true,
            Tabla = dto.Tabla,
            RegistroId = dto.RegistroId,
        };

        if (dto.Provincia is not null)
        {
            respuesta.Provincia = MapearProvinciaContrato(dto.Provincia);
        }

        if (dto.Canton is not null)
        {
            respuesta.Canton = MapearCantonContrato(dto.Canton);
        }

        if (dto.Parroquia is not null)
        {
            respuesta.Parroquia = MapearParroquiaContrato(dto.Parroquia);
        }

        if (dto.TipoRelacion is not null)
        {
            respuesta.TipoRelacion = MapearTipoRelacionContrato(dto.TipoRelacion);
        }

        return respuesta;
    }

    private static ProvinciaDatosContrato MapearProvinciaContrato(ProvinciaDto dto) => new()
    {
        ProvinciaId = dto.ProvinciaId,
        Nombre = dto.Nombre,
    };

    private static CantonDatosContrato MapearCantonContrato(CantonDto dto) => new()
    {
        CantonId = dto.CantonId,
        ProvinciaId = dto.ProvinciaId,
        Nombre = dto.Nombre,
    };

    private static ParroquiaDatosContrato MapearParroquiaContrato(ParroquiaDto dto) => new()
    {
        ParroquiaId = dto.ParroquiaId,
        CantonId = dto.CantonId,
        Nombre = dto.Nombre,
        Tipo = dto.Tipo switch
        {
            "URBANA" => TipoParroquiaContrato.TipoParroquiaUrbana,
            "RURAL" => TipoParroquiaContrato.TipoParroquiaRural,
            _ => TipoParroquiaContrato.TipoParroquiaNoEspecificado,
        },
    };

    private static TipoRelacionDatosContrato MapearTipoRelacionContrato(TipoRelacionDto dto) => new()
    {
        TipoRelacionId = dto.TipoRelacionId.ToString("D"),
        Codigo = dto.Codigo,
        GradoMaximo = dto.GradoMaximo,
    };

    private static Error MapearErrorAplicacion(ErrorAplicacion error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    /// <summary>
    /// Registra una solicitud de derechos del titular LOPDP calculando su fecha límite
    ///
    /// </summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarSolicitudDerechoRespuesta> RegistrarSolicitudDerecho(
        RegistrarSolicitudDerechoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioDerechosTitular();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.SocioId, out var socioId))
        {
            return new RegistrarSolicitudDerechoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-PER-SOCIO-ID", "El identificador del socio titular no tiene formato UUID válido."),
            };
        }

        if (!TryParsearFechaHoraUtcOpcional(request.RecibidaUtc, out var recibidaUtc))
        {
            return new RegistrarSolicitudDerechoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-FECHA-RECEPCION", "La fecha y hora UTC de recepción no tiene un formato ISO 8601 válido."),
            };
        }

        var respuesta = await servicio.RegistrarSolicitud(
            new RegistrarSolicitudDerechoComando(
                comandoId,
                socioId,
                ConvertirDerechoTexto(request.Derecho),
                recibidaUtc),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new RegistrarSolicitudDerechoRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new RegistrarSolicitudDerechoRespuesta
        {
            Exito = true,
            Solicitud = MapearSolicitudDerechoContrato(respuesta.Datos),
        };
    }

    /// <summary>
    /// Documenta la respuesta motivada a una solicitud LOPDP respetando la conservación documental
    /// sin borrado físico.
    /// </summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ResponderSolicitudDerechoRespuesta> ResponderSolicitudDerecho(
        ResponderSolicitudDerechoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioDerechosTitular();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.SolicitudDerechoId, out var solicitudId))
        {
            return new ResponderSolicitudDerechoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-SOLICITUD-ID", "El identificador de la solicitud no tiene formato UUID válido."),
            };
        }

        if (!TryParsearFechaHoraUtcOpcional(request.RespondidaUtc, out var respondidaUtc))
        {
            return new ResponderSolicitudDerechoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-FECHA-RESPUESTA", "La fecha y hora UTC de respuesta no tiene un formato ISO 8601 válido."),
            };
        }

        var respuesta = await servicio.Responder(
            new ResponderSolicitudDerechoComando(
                comandoId,
                solicitudId,
                ConvertirResultadoDerechoTexto(request.Resultado),
                request.Motivo,
                NormalizarTextoOpcional(request.SustentoConservacion),
                respondidaUtc),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ResponderSolicitudDerechoRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new ResponderSolicitudDerechoRespuesta
        {
            Exito = true,
            Solicitud = MapearSolicitudDerechoContrato(respuesta.Datos),
        };
    }

    /// <summary>
    /// Genera la exportación estructurada de datos personales (<c>CSV</c>/<c>JSON</c>) para
    /// portabilidad LOPDP Art. 17.
    /// </summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ExportarDatosPortabilidadRespuesta> ExportarDatosPortabilidad(
        ExportarDatosPortabilidadSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioDerechosTitular();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.SolicitudDerechoId, out var solicitudId))
        {
            return new ExportarDatosPortabilidadRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-SOLICITUD-ID", "El identificador de la solicitud no tiene formato UUID válido."),
            };
        }

        var respuesta = await servicio.ExportarDatosPortabilidad(
            new ExportarDatosPortabilidadComando(
                comandoId,
                solicitudId,
                ConvertirFormatoPortabilidadTexto(request.Formato),
                request.TitularAcreditado,
                request.TratamientoAutomatizado,
                request.ExisteExcepcionLegal,
                NormalizarTextoOpcional(request.DetalleExcepcionLegal)),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ExportarDatosPortabilidadRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        var datos = respuesta.Datos;
        return new ExportarDatosPortabilidadRespuesta
        {
            Exito = true,
            SolicitudDerechoId = datos.SolicitudDerechoId.ToString("D"),
            SocioId = datos.SocioId.ToString("D"),
            Formato = ConvertirFormatoPortabilidadContrato(datos.Formato),
            TipoContenido = datos.TipoContenido,
            NombreArchivo = datos.NombreArchivo,
            Contenido = ByteString.CopyFrom(datos.Contenido),
            HuellaSha256 = datos.HuellaSha256,
            AccesoDatoId = datos.AccesoDatoId.ToString("D"),
            ExportadoEnUtc = FormatearFechaHoraUtc(datos.ExportadoEnUtc),
        };
    }

    /// <summary>Lista las solicitudes de derechos del titular registradas.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarSolicitudesDerechosRespuesta> ListarSolicitudesDerechos(
        ListarSolicitudesDerechosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuidOpcional(
            request.SocioId,
            "E-PER-SOCIO-ID",
            "El identificador del socio no tiene formato UUID válido.",
            out var socioId,
            out var errorSocio))
        {
            return new ListarSolicitudesDerechosRespuesta { Exito = false, Error = errorSocio };
        }

        var servicio = ResolverServicioDerechosTitular();
        var respuesta = await servicio.ListarSolicitudes(socioId, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ListarSolicitudesDerechosRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        var salida = new ListarSolicitudesDerechosRespuesta { Exito = true };
        salida.Solicitudes.AddRange(respuesta.Datos.Select(MapearSolicitudDerechoContrato));
        return salida;
    }

    private ServicioAtenderDerechosDelTitular ResolverServicioDerechosTitular() =>
        servicioDerechosTitular ?? throw new InvalidOperationException(
            "El servicio ServicioAtenderDerechosDelTitular no está configurado en SeguridadYAdministracionGrpc.");

    private static bool TryParsearFechaHoraUtcOpcional(string? texto, out DateTimeOffset? fechaUtc)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            fechaUtc = null;
            return true;
        }

        if (DateTimeOffset.TryParse(
            texto,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parseada))
        {
            fechaUtc = parseada;
            return true;
        }

        fechaUtc = null;
        return false;
    }

    private static string ConvertirDerechoTexto(DerechoTitularContrato derecho) => derecho switch
    {
        DerechoTitularContrato.DerechoTitularAcceso => "ACCESO",
        DerechoTitularContrato.DerechoTitularRectificacion => "RECTIFICACION",
        DerechoTitularContrato.DerechoTitularEliminacion => "ELIMINACION",
        DerechoTitularContrato.DerechoTitularOposicion => "OPOSICION",
        DerechoTitularContrato.DerechoTitularPortabilidad => "PORTABILIDAD",
        DerechoTitularContrato.DerechoTitularSuspension => "SUSPENSION",
        DerechoTitularContrato.DerechoTitularNoDecisionAutomatizada => "NO_DECISION_AUTOMATIZADA",
        _ => string.Empty,
    };

    private static DerechoTitularContrato ConvertirDerechoContrato(string derecho) => derecho switch
    {
        "ACCESO" => DerechoTitularContrato.DerechoTitularAcceso,
        "RECTIFICACION" => DerechoTitularContrato.DerechoTitularRectificacion,
        "ELIMINACION" => DerechoTitularContrato.DerechoTitularEliminacion,
        "OPOSICION" => DerechoTitularContrato.DerechoTitularOposicion,
        "PORTABILIDAD" => DerechoTitularContrato.DerechoTitularPortabilidad,
        "SUSPENSION" => DerechoTitularContrato.DerechoTitularSuspension,
        "NO_DECISION_AUTOMATIZADA" => DerechoTitularContrato.DerechoTitularNoDecisionAutomatizada,
        _ => DerechoTitularContrato.DerechoTitularNoEspecificado,
    };

    private static string ConvertirResultadoDerechoTexto(ResultadoSolicitudDerechoContrato resultado) => resultado switch
    {
        ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoAtendida => "ATENDIDA",
        ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoNegada => "NEGADA",
        _ => string.Empty,
    };

    private static ResultadoSolicitudDerechoContrato ConvertirResultadoDerechoContrato(string? resultado) => resultado switch
    {
        "ATENDIDA" => ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoAtendida,
        "NEGADA" => ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoNegada,
        _ => ResultadoSolicitudDerechoContrato.ResultadoSolicitudDerechoNoEspecificado,
    };

    private static string ConvertirFormatoPortabilidadTexto(FormatoPortabilidadContrato formato) => formato switch
    {
        FormatoPortabilidadContrato.FormatoPortabilidadCsv => "CSV",
        FormatoPortabilidadContrato.FormatoPortabilidadJson => "JSON",
        _ => string.Empty,
    };

    private static FormatoPortabilidadContrato ConvertirFormatoPortabilidadContrato(string formato) => formato switch
    {
        "CSV" => FormatoPortabilidadContrato.FormatoPortabilidadCsv,
        "JSON" => FormatoPortabilidadContrato.FormatoPortabilidadJson,
        _ => FormatoPortabilidadContrato.FormatoPortabilidadNoEspecificado,
    };

    private static SolicitudDerechoDatosContrato MapearSolicitudDerechoContrato(SolicitudDerechoDto dto) => new()
    {
        SolicitudDerechoId = dto.SolicitudDerechoId.ToString("D"),
        SocioId = dto.SocioId.ToString("D"),
        Derecho = ConvertirDerechoContrato(dto.Derecho),
        RecibidaUtc = FormatearFechaHoraUtc(dto.RecibidaUtc),
        FechaLimite = FormatearFecha(dto.FechaLimite),
        RespondidaUtc = dto.RespondidaUtc is { } resp ? FormatearFechaHoraUtc(resp) : string.Empty,
        Resultado = ConvertirResultadoDerechoContrato(dto.Resultado),
        CodigoParametroPlazo = dto.CodigoParametroPlazo,
        SubsisteConservacionLegal = dto.SubsisteConservacionLegal,
        SustentoConservacion = dto.SustentoConservacion ?? string.Empty,
        AccesoDatoId = dto.AccesoDatoId?.ToString("D") ?? string.Empty,
    };

    /// <summary>
    /// Registra un incidente de seguridad con sus evidencias y calcula los vencimientos LOPDP
    ///
    /// </summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarIncidenteSeguridadRespuesta> RegistrarIncidenteSeguridad(
        RegistrarIncidenteSeguridadSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioIncidenteSeguridad();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        if (!TryParsearFechaHoraUtcOpcional(request.DetectadoUtc, out var detectadoUtc))
        {
            return new RegistrarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-FECHA-DETECCION", "La fecha y hora UTC de detección no tiene un formato ISO 8601 válido."),
            };
        }

        if (!TryParsearFechaHoraUtcOpcional(request.FechaConocimientoUtc, out var fechaConocimientoUtc))
        {
            return new RegistrarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-FECHA-CONOCIMIENTO", "La fecha y hora UTC de conocimiento no tiene un formato ISO 8601 válido."),
            };
        }

        if (!TryParsearListaUuids(request.ArchivoEvidenciaIds, "E-CMP-ARCHIVO-ID", "Los identificadores de archivo de evidencia deben tener formato UUID válido.", out var evidencias, out var errorEvidencia))
        {
            return new RegistrarIncidenteSeguridadRespuesta { Exito = false, Error = errorEvidencia };
        }

        var respuesta = await servicio.RegistrarIncidente(
            new RegistrarIncidenteSeguridadComando(
                comandoId,
                detectadoUtc ?? default,
                fechaConocimientoUtc,
                ConvertirTipoIncidenteTexto(request.Tipo),
                request.AfectaDatosPersonales,
                request.TitularesAfectados,
                request.Medidas,
                evidencias),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new RegistrarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new RegistrarIncidenteSeguridadRespuesta
        {
            Exito = true,
            Incidente = MapearIncidenteContrato(respuesta.Datos),
        };
    }

    /// <summary>Actualiza las medidas de contención y fecha de conocimiento del incidente.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarContencionIncidenteRespuesta> RegistrarContencionIncidente(
        RegistrarContencionIncidenteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioIncidenteSeguridad();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.IncidenteId, out var incidenteId))
        {
            return new RegistrarContencionIncidenteRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-INCIDENTE-ID", "El identificador del incidente no tiene formato UUID válido."),
            };
        }

        if (!TryParsearFechaHoraUtcOpcional(request.FechaConocimientoUtc, out var fechaConocimientoUtc))
        {
            return new RegistrarContencionIncidenteRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-FECHA-CONOCIMIENTO", "La fecha y hora UTC de conocimiento no tiene un formato ISO 8601 válido."),
            };
        }

        if (!TryParsearListaUuids(request.ArchivoEvidenciaIds, "E-CMP-ARCHIVO-ID", "Los identificadores de archivo de evidencia deben tener formato UUID válido.", out var evidencias, out var errorEvidencia))
        {
            return new RegistrarContencionIncidenteRespuesta { Exito = false, Error = errorEvidencia };
        }

        var respuesta = await servicio.RegistrarContencion(
            new RegistrarContencionIncidenteComando(
                comandoId,
                incidenteId,
                request.Medidas,
                fechaConocimientoUtc,
                evidencias),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new RegistrarContencionIncidenteRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new RegistrarContencionIncidenteRespuesta
        {
            Exito = true,
            Incidente = MapearIncidenteContrato(respuesta.Datos),
        };
    }

    /// <summary>Marca la excepción de riesgo improbable LOPDP Art. 43 con justificación documentada.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<MarcarRiesgoImprobableIncidenteRespuesta> MarcarRiesgoImprobableIncidente(
        MarcarRiesgoImprobableIncidenteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioIncidenteSeguridad();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.IncidenteId, out var incidenteId))
        {
            return new MarcarRiesgoImprobableIncidenteRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-INCIDENTE-ID", "El identificador del incidente no tiene formato UUID válido."),
            };
        }

        var respuesta = await servicio.MarcarRiesgoImprobable(
            new MarcarRiesgoImprobableComando(comandoId, incidenteId, request.JustificacionRiesgo),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new MarcarRiesgoImprobableIncidenteRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new MarcarRiesgoImprobableIncidenteRespuesta
        {
            Exito = true,
            Incidente = MapearIncidenteContrato(respuesta.Datos),
        };
    }

    /// <summary>Documenta de forma separada la notificación manual a SPDP, SEPS, CSIRT, titulares o desde encargado.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<NotificarIncidenteSeguridadRespuesta> NotificarIncidenteSeguridad(
        NotificarIncidenteSeguridadSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioIncidenteSeguridad();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.IncidenteId, out var incidenteId))
        {
            return new NotificarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-INCIDENTE-ID", "El identificador del incidente no tiene formato UUID válido."),
            };
        }

        if (!TryParsearFechaHoraUtcOpcional(request.FechaNotificacionUtc, out var fechaNotificacionUtc))
        {
            return new NotificarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-FECHA-NOTIFICACION", "La fecha y hora UTC de notificación no tiene un formato ISO 8601 válido."),
            };
        }

        var respuesta = await servicio.NotificarIncidente(
            new NotificarIncidenteSeguridadComando(
                comandoId,
                incidenteId,
                ConvertirDestinatarioIncidenteTexto(request.Destinatario),
                fechaNotificacionUtc ?? default),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new NotificarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new NotificarIncidenteSeguridadRespuesta
        {
            Exito = true,
            Incidente = MapearIncidenteContrato(respuesta.Datos),
        };
    }

    /// <summary>Cierra el incidente registrando sus medidas correctivas definitivas.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CerrarIncidenteSeguridadRespuesta> CerrarIncidenteSeguridad(
        CerrarIncidenteSeguridadSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioIncidenteSeguridad();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        if (!TryParsearUuid(request.IncidenteId, out var incidenteId))
        {
            return new CerrarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUD-INCIDENTE-ID", "El identificador del incidente no tiene formato UUID válido."),
            };
        }

        if (!TryParsearListaUuids(request.ArchivoEvidenciaIds, "E-CMP-ARCHIVO-ID", "Los identificadores de archivo de evidencia deben tener formato UUID válido.", out var evidencias, out var errorEvidencia))
        {
            return new CerrarIncidenteSeguridadRespuesta { Exito = false, Error = errorEvidencia };
        }

        var respuesta = await servicio.CerrarIncidente(
            new CerrarIncidenteSeguridadComando(comandoId, incidenteId, request.MedidasCorrectivas, evidencias),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new CerrarIncidenteSeguridadRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        return new CerrarIncidenteSeguridadRespuesta
        {
            Exito = true,
            Incidente = MapearIncidenteContrato(respuesta.Datos),
        };
    }

    /// <summary>Lista los incidentes de seguridad con sus vencimientos calculados desde la normativa vigente.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarIncidentesSeguridadRespuesta> ListarIncidentesSeguridad(
        ListarIncidentesSeguridadSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioIncidenteSeguridad();
        bool? filtro = request.HasSoloDatosPersonales ? request.SoloDatosPersonales : null;
        var respuesta = await servicio.ListarIncidentes(filtro, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ListarIncidentesSeguridadRespuesta
            {
                Exito = false,
                Error = MapearErrorAplicacion(respuesta.Error!),
            };
        }

        var salida = new ListarIncidentesSeguridadRespuesta { Exito = true };
        salida.Incidentes.AddRange(respuesta.Datos.Select(MapearIncidenteContrato));
        return salida;
    }

    private ServicioGestionarIncidenteDeSeguridad ResolverServicioIncidenteSeguridad() =>
        servicioIncidenteSeguridad ?? throw new InvalidOperationException(
            "El servicio ServicioGestionarIncidenteDeSeguridad no está configurado en SeguridadYAdministracionGrpc.");

    private static bool TryParsearListaUuids(
        IEnumerable<string> textos,
        string codigoError,
        string mensajeError,
        out IReadOnlyList<Guid> ids,
        out Error? error)
    {
        var lista = new List<Guid>();
        foreach (var texto in textos)
        {
            if (!TryParsearUuid(texto, out var id))
            {
                ids = [];
                error = CrearErrorFuncional(codigoError, mensajeError);
                return false;
            }

            lista.Add(id);
        }

        ids = lista;
        error = null;
        return true;
    }

    private static string ConvertirTipoIncidenteTexto(TipoIncidenteSeguridadContrato tipo) => tipo switch
    {
        TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadAccesoIndebido => "ACCESO_INDEBIDO",
        TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadFuga => "FUGA",
        TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadAlteracion => "ALTERACION",
        TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadPerdida => "PERDIDA",
        _ => string.Empty,
    };

    private static TipoIncidenteSeguridadContrato ConvertirTipoIncidenteContrato(string tipo) => tipo switch
    {
        "ACCESO_INDEBIDO" => TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadAccesoIndebido,
        "FUGA" => TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadFuga,
        "ALTERACION" => TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadAlteracion,
        "PERDIDA" => TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadPerdida,
        _ => TipoIncidenteSeguridadContrato.TipoIncidenteSeguridadNoEspecificado,
    };

    private static string ConvertirDestinatarioIncidenteTexto(DestinatarioIncidenteContrato destinatario) => destinatario switch
    {
        DestinatarioIncidenteContrato.DestinatarioIncidenteAutoridad => "AUTORIDAD",
        DestinatarioIncidenteContrato.DestinatarioIncidenteSeps => "SEPS",
        DestinatarioIncidenteContrato.DestinatarioIncidenteCsirt => "CSIRT",
        DestinatarioIncidenteContrato.DestinatarioIncidenteTitulares => "TITULARES",
        DestinatarioIncidenteContrato.DestinatarioIncidenteEncargado => "ENCARGADO",
        _ => string.Empty,
    };

    private static IncidenteSeguridadDatosContrato MapearIncidenteContrato(IncidenteSeguridadDto dto)
    {
        var contrato = new IncidenteSeguridadDatosContrato
        {
            IncidenteId = dto.IncidenteId.ToString("D"),
            DetectadoUtc = FormatearFechaHoraUtc(dto.DetectadoUtc),
            FechaConocimientoUtc = dto.FechaConocimientoUtc is { } con ? FormatearFechaHoraUtc(con) : string.Empty,
            Tipo = ConvertirTipoIncidenteContrato(dto.Tipo),
            AfectaDatosPersonales = dto.AfectaDatosPersonales,
            TitularesAfectados = dto.TitularesAfectados,
            NotificadoAutoridadUtc = dto.NotificadoAutoridadUtc is { } na ? FormatearFechaHoraUtc(na) : string.Empty,
            NotificadoSepsUtc = dto.NotificadoSepsUtc is { } ns ? FormatearFechaHoraUtc(ns) : string.Empty,
            NotificadoCsirtUtc = dto.NotificadoCsirtUtc is { } nc ? FormatearFechaHoraUtc(nc) : string.Empty,
            NotificadoTitularesUtc = dto.NotificadoTitularesUtc is { } nt ? FormatearFechaHoraUtc(nt) : string.Empty,
            NotificadoDesdeEncargadoUtc = dto.NotificadoDesdeEncargadoUtc is { } ne ? FormatearFechaHoraUtc(ne) : string.Empty,
            RiesgoImprobable = dto.RiesgoImprobable,
            JustificacionRiesgo = dto.JustificacionRiesgo ?? string.Empty,
            Medidas = dto.Medidas,
            FechaLimiteAutoridades = FormatearFechaOpcional(dto.FechaLimiteAutoridades),
            FechaLimiteTitulares = FormatearFechaOpcional(dto.FechaLimiteTitulares),
            FechaLimiteEncargado = FormatearFechaOpcional(dto.FechaLimiteEncargado),
            PlazoAutoridadesValor = dto.PlazoAutoridadesValor ?? 0,
            PlazoTitularesValor = dto.PlazoTitularesValor ?? 0,
            PlazoEncargadoValor = dto.PlazoEncargadoValor ?? 0,
            AutoridadEnPlazo = dto.AutoridadEnPlazo ?? false,
            SepsEnPlazo = dto.SepsEnPlazo ?? false,
            CsirtEnPlazo = dto.CsirtEnPlazo ?? false,
            TitularesEnPlazo = dto.TitularesEnPlazo ?? false,
            EncargadoEnPlazo = dto.EncargadoEnPlazo ?? false,
        };

        contrato.ArchivoEvidenciaIds.AddRange(dto.ArchivoEvidenciaIds.Select(static id => id.ToString("D")));
        return contrato;
    }
}
