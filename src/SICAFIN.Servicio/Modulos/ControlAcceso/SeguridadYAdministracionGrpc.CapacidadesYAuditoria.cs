using System.Globalization;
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
    /// <summary>Lista las capacidades institucionales configuradas y su estado vigente.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarCapacidadesInstitucionalesRespuesta> ListarCapacidadesInstitucionales(
        ListarCapacidadesInstitucionalesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioCapacidades is null)
        {
            return new ListarCapacidadesInstitucionalesRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de capacidades institucionales no está disponible."),
            };
        }

        var res = await servicioCapacidades.ListarParaServicio(context.CancellationToken).ConfigureAwait(false);
        if (!res.Exito || res.Datos is null)
        {
            return new ListarCapacidadesInstitucionalesRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var respuesta = new ListarCapacidadesInstitucionalesRespuesta { Exito = true };
        foreach (var item in res.Datos)
        {
            respuesta.Capacidades.Add(MapearCapacidadContrato(item));
        }

        return respuesta;
    }

    /// <summary>Actualiza el estado y modalidad de una capacidad institucional configurable.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ActualizarCapacidadInstitucionalRespuesta> ActualizarCapacidadInstitucional(
        ActualizarCapacidadInstitucionalSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioCapacidades is null)
        {
            return new ActualizarCapacidadInstitucionalRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de capacidades institucionales no está disponible."),
            };
        }

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new ActualizarCapacidadInstitucionalRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearFecha(request.VigenteDesde, out var vigenteDesde))
        {
            return new ActualizarCapacidadInstitucionalRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-INS-CAPACIDAD-FECHA", "La fecha de inicio de vigencia debe tener formato yyyy-MM-dd."),
            };
        }

        if (!TryParsearFechaOpcional(request.VigenteHasta, out var vigenteHasta))
        {
            return new ActualizarCapacidadInstitucionalRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-INS-CAPACIDAD-FECHA", "La fecha de fin de vigencia debe tener formato yyyy-MM-dd."),
            };
        }

        var res = await servicioCapacidades.ActualizarParaServicio(
            comandoId,
            request.CodigoCapacidad,
            request.NuevoEstado,
            request.NuevaModalidad,
            vigenteDesde,
            vigenteHasta,
            NormalizarTextoOpcional(request.MotivoCambio),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new ActualizarCapacidadInstitucionalRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        return new ActualizarCapacidadInstitucionalRespuesta
        {
            Exito = true,
            Capacidad = MapearCapacidadContrato(res.Datos),
        };
    }

    /// <summary>Registra una referencia de autorización institucional externa.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarAutorizacionExternaRespuesta> RegistrarAutorizacionExterna(
        RegistrarAutorizacionExternaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioAutorizacionesExternas is null)
        {
            return new RegistrarAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de autorizaciones externas no está disponible."),
            };
        }

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new RegistrarAutorizacionExternaRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearFechaOpcional(request.FechaAutorizacion, out var fechaAutorizacion))
        {
            return new RegistrarAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-AUT-FECHA", "La fecha de autorización debe tener formato yyyy-MM-dd."),
            };
        }

        if (!TryParsearUuidOpcional(
                request.DocumentoId,
                "E-AUT-DOC",
                "El identificador de documento debe tener formato UUID.",
                out var documentoId,
                out var errorDoc))
        {
            return new RegistrarAutorizacionExternaRespuesta { Exito = false, Error = errorDoc };
        }

        var res = await servicioAutorizacionesExternas.RegistrarParaServicio(
            new RegistrarAutorizacionExternaComando(
                comandoId,
                request.Referencia,
                fechaAutorizacion,
                NormalizarTextoOpcional(request.EmitidaPor),
                documentoId,
                NormalizarTextoOpcional(request.Observacion)),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new RegistrarAutorizacionExternaRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        return new RegistrarAutorizacionExternaRespuesta
        {
            Exito = true,
            Autorizacion = MapearAutorizacionContrato(res.Datos),
        };
    }

    /// <summary>Lista referencias de autorizaciones externas registradas.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarAutorizacionesExternasRespuesta> ListarAutorizacionesExternas(
        ListarAutorizacionesExternasSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioAutorizacionesExternas is null)
        {
            return new ListarAutorizacionesExternasRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de autorizaciones externas no está disponible."),
            };
        }

        var limite = request.Limite > 0 ? request.Limite : 100;
        var res = await servicioAutorizacionesExternas.ListarParaServicio(
            NormalizarTextoOpcional(request.FiltroReferencia),
            limite,
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new ListarAutorizacionesExternasRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var respuesta = new ListarAutorizacionesExternasRespuesta { Exito = true };
        foreach (var item in res.Datos)
        {
            respuesta.Autorizaciones.Add(MapearAutorizacionContrato(item));
        }

        return respuesta;
    }

    /// <summary>Consulta el historial funcional de auditoría (Audit Trail).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarHistorialAuditoriaRespuesta> ConsultarHistorialAuditoria(
        ConsultarHistorialAuditoriaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioHistorialAuditoria is null)
        {
            return new ConsultarHistorialAuditoriaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de historial de auditoría no está disponible."),
            };
        }

        if (!TryExtraerFiltrosAuditoria(request, out var usuarioId, out var desdeUtc, out var hastaUtc, out var errorFiltro))
        {
            return new ConsultarHistorialAuditoriaRespuesta { Exito = false, Error = errorFiltro };
        }

        var res = await servicioHistorialAuditoria.ConsultarParaServicio(
            usuarioId,
            NormalizarTextoOpcional(request.Modulo),
            NormalizarTextoOpcional(request.Operacion),
            NormalizarTextoOpcional(request.Entidad),
            NormalizarTextoOpcional(request.RecursoId),
            NormalizarTextoOpcional(request.Resultado),
            desdeUtc,
            hastaUtc,
            request.Limite > 0 ? request.Limite : 200,
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new ConsultarHistorialAuditoriaRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        var respuesta = new ConsultarHistorialAuditoriaRespuesta { Exito = true };
        foreach (var item in res.Datos)
        {
            respuesta.Entradas.Add(MapearEntradaHistorialContrato(item));
        }

        return respuesta;
    }

    /// <summary>Exporta el historial funcional de auditoría en formato CSV.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ExportarHistorialAuditoriaCsvRespuesta> ExportarHistorialAuditoriaCsv(
        ConsultarHistorialAuditoriaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioHistorialAuditoria is null)
        {
            return new ExportarHistorialAuditoriaCsvRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de historial de auditoría no está disponible."),
            };
        }

        if (!TryExtraerFiltrosAuditoria(request, out var usuarioId, out var desdeUtc, out var hastaUtc, out var errorFiltro))
        {
            return new ExportarHistorialAuditoriaCsvRespuesta { Exito = false, Error = errorFiltro };
        }

        var res = await servicioHistorialAuditoria.ExportarCsvParaServicio(
            usuarioId,
            NormalizarTextoOpcional(request.Modulo),
            NormalizarTextoOpcional(request.Operacion),
            NormalizarTextoOpcional(request.Entidad),
            NormalizarTextoOpcional(request.RecursoId),
            NormalizarTextoOpcional(request.Resultado),
            desdeUtc,
            hastaUtc,
            request.Limite > 0 ? request.Limite : 500,
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new ExportarHistorialAuditoriaCsvRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        return new ExportarHistorialAuditoriaCsvRespuesta
        {
            Exito = true,
            ContenidoCsv = res.Datos,
        };
    }

    /// <summary>Verifica la integridad criptográfica de la cadena técnica de auditoría.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<VerificarIntegridadHistorialAuditoriaRespuesta> VerificarIntegridadHistorialAuditoria(
        VerificarIntegridadHistorialAuditoriaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioHistorialAuditoria is null)
        {
            return new VerificarIntegridadHistorialAuditoriaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-SRV-NO-CONFIGURADO", "El servicio de historial de auditoría no está disponible."),
            };
        }

        var res = await servicioHistorialAuditoria.VerificarIntegridadParaServicio(context.CancellationToken)
            .ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new VerificarIntegridadHistorialAuditoriaRespuesta { Exito = false, Error = MapearErrorAplicacion(res) };
        }

        return new VerificarIntegridadHistorialAuditoriaRespuesta
        {
            Exito = true,
            CadenaIntegra = res.Datos.CadenaIntegra,
            RupturasDetectadas = res.Datos.RupturasDetectadas,
            VerificadoEnUtc = FormatearFechaHoraUtc(res.Datos.VerificadoEnUtc),
        };
    }

    private static bool TryExtraerFiltrosAuditoria(
        ConsultarHistorialAuditoriaSolicitud request,
        out Guid? usuarioId,
        out DateTimeOffset? desdeUtc,
        out DateTimeOffset? hastaUtc,
        out Error? error)
    {
        desdeUtc = null;
        hastaUtc = null;

        if (!TryParsearUuidOpcional(
                request.UsuarioId,
                "E-AUD-USUARIO",
                "El identificador de usuario no tiene el formato UUID requerido.",
                out usuarioId,
                out error))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(request.DesdeUtc))
        {
            if (!DateTimeOffset.TryParse(request.DesdeUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var desde))
            {
                error = CrearErrorFuncional("E-AUD-FECHA", "La fecha/hora inicial debe tener formato ISO-8601 válido.");
                return false;
            }

            desdeUtc = desde;
        }

        if (!string.IsNullOrWhiteSpace(request.HastaUtc))
        {
            if (!DateTimeOffset.TryParse(request.HastaUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var hasta))
            {
                error = CrearErrorFuncional("E-AUD-FECHA", "La fecha/hora final debe tener formato ISO-8601 válido.");
                return false;
            }

            hastaUtc = hasta;
        }

        error = null;
        return true;
    }

    private static Error MapearErrorAplicacion<T>(RespuestaAplicacion<T> respuesta) =>
        CrearError(
            respuesta.Error?.Codigo,
            respuesta.Error?.Mensaje,
            respuesta.Error?.EsTecnico ?? false,
            CodigoErrorPorDefecto,
            "No se pudo completar la operación solicitada.");

    private static CapacidadInstitucionalContrato MapearCapacidadContrato(CapacidadInstitucionalServicioDto d) => new()
    {
        CapacidadInstitucionId = d.CapacidadInstitucionId.ToString("D"),
        Codigo = d.Codigo,
        Nombre = d.Nombre,
        Categoria = d.Categoria,
        PuedeDeshabilitarse = d.PuedeDeshabilitarse,
        PermiteModalidadExterna = d.PermiteModalidadExterna,
        Descripcion = d.Descripcion,
        Estado = d.Estado,
        Modalidad = d.Modalidad,
        PermiteOperacionEscritura = d.PermiteOperacionEscritura,
        PermiteConsulta = d.PermiteConsulta,
        VigenteDesde = FormatearFecha(d.VigenteDesde),
        VigenteHasta = FormatearFechaOpcional(d.VigenteHasta),
        MotivoCambio = d.MotivoCambio ?? string.Empty,
        ActualizadoEnUtc = FormatearFechaHoraUtc(d.ActualizadoEn),
    };

    private static AutorizacionExternaContrato MapearAutorizacionContrato(AutorizacionExternaDto d) => new()
    {
        AutorizacionId = d.AutorizacionId.ToString("D"),
        Referencia = d.Referencia,
        FechaAutorizacion = FormatearFechaOpcional(d.FechaAutorizacion),
        EmitidaPor = d.EmitidaPor ?? string.Empty,
        DocumentoId = d.DocumentoId?.ToString("D") ?? string.Empty,
        Observacion = d.Observacion ?? string.Empty,
        RegistradoPor = d.RegistradoPor.ToString("D"),
        RegistradoEnUtc = FormatearFechaHoraUtc(d.RegistradoEn),
    };

    private static EntradaHistorialAuditoriaContrato MapearEntradaHistorialContrato(EntradaHistorialAuditoriaServicioDto d) => new()
    {
        EventoOperacionId = d.EventoOperacionId.ToString("D"),
        FechaHoraUtc = FormatearFechaHoraUtc(d.FechaHoraUtc),
        NombreUsuario = d.NombreUsuario,
        Dispositivo = d.Dispositivo,
        Ip = d.Ip,
        Modulo = d.Modulo,
        Operacion = d.Operacion,
        Entidad = d.Entidad,
        RecursoId = d.RecursoId,
        Resultado = d.Resultado,
        Motivo = d.Motivo ?? string.Empty,
        AutorizacionId = d.AutorizacionId?.ToString("D") ?? string.Empty,
        ReferenciaAutorizacion = d.ReferenciaAutorizacion ?? string.Empty,
        AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
        ComprobanteCodigo = d.ComprobanteCodigo ?? string.Empty,
        DetalleResumen = d.DetalleResumen ?? string.Empty,
    };
}
