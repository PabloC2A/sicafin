using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Credito;

/// <summary>
/// Adaptador gRPC del módulo Originación de crédito (
/// ); valida sintaxis estricta de transporte y delega
/// la lógica transaccional en la capa de Aplicación.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class CreditoGrpc(
    ServicioCompletarExpedienteDeCredito servicio,
    ServicioRecibirSolicitudDeCredito? servicioRecibirSolicitud = null,
    ServicioAnalizarCapacidadDePago? servicioAnalizarCapacidad = null,
    ServicioResolverSolicitudEnComite? servicioResolverEnComite = null,
    ServicioConcederCredito? servicioConcederCredito = null,
    ServicioDesembolsarCredito? servicioDesembolsarCredito = null,
    ServicioListarCreditoYSolicitudes? servicioListado = null)
    : ServicioCredito.ServicioCreditoBase
{
    private readonly ServicioCompletarExpedienteDeCredito _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

    private readonly ServicioRecibirSolicitudDeCredito? _servicioRecibirSolicitud = servicioRecibirSolicitud;

    private readonly ServicioAnalizarCapacidadDePago? _servicioAnalizarCapacidad = servicioAnalizarCapacidad;

    private readonly ServicioResolverSolicitudEnComite? _servicioResolverEnComite = servicioResolverEnComite;

    private readonly ServicioConcederCredito? _servicioConcederCredito = servicioConcederCredito;

    private readonly ServicioDesembolsarCredito? _servicioDesembolsarCredito = servicioDesembolsarCredito;

    /// <summary>Consulta paginada de créditos o solicitudes con identificación enmascarada.</summary>
    public override async Task<ListarCreditoYSolicitudesRespuesta> ListarCreditoYSolicitudes(
        ListarCreditoYSolicitudesSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (servicioListado is null)
        {
            return new ListarCreditoYSolicitudesRespuesta
            {
                Error = CrearError("E-CRE-SERVICIO-NO-DISPONIBLE", "El listado no está configurado.", true),
            };
        }

        var resultado = await servicioListado.ListarAsync(
            new(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina, request.Solicitudes),
            context.CancellationToken).ConfigureAwait(false);
        if (resultado.Pagina is not { } pagina)
        {
            return new ListarCreditoYSolicitudesRespuesta
            {
                Error = CrearError(resultado.CodigoError ?? "E-CRE-LISTADO",
                    resultado.MensajeError ?? "No se pudo consultar el listado.", resultado.EsErrorTecnico),
            };
        }

        var salida = new ListarCreditoYSolicitudesRespuesta { Exito = true, TotalRegistros = pagina.TotalRegistros };
        foreach (var (estado, cantidad) in pagina.ConteosPorEstado)
        {
            salida.ConteosPorEstado.Add(estado, cantidad);
        }

        foreach (var fila in pagina.Filas)
        {
            salida.Filas.Add(new FilaCreditoYSolicitud
            {
                CreditoId = fila.CreditoId,
                SolicitudId = fila.SolicitudId,
                NumeroOperacion = fila.NumeroOperacion,
                NombreSocio = fila.NombreSocio,
                IdentificacionEnmascarada = fila.IdentificacionEnmascarada,
                Estado = fila.Estado,
                MontoCentavos = fila.MontoCentavos,
            });
        }

        return salida;
    }

    /// <summary>Recibe una solicitud de crédito, abre su expediente y devuelve los documentos por entregar.</summary>
    public override async Task<PresentarSolicitudCreditoRespuesta> PresentarSolicitudCredito(
        PresentarSolicitudCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioRecibirSolicitud is null)
        {
            return FalloPresentarSolicitud(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de recepción de solicitudes de crédito no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloPresentarSolicitud(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SocioId, out var socioId))
        {
            return FalloPresentarSolicitud(
                "E-CRE-SOCIO-ID",
                "El identificador del socio no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.ProductoId, out var productoId))
        {
            return FalloPresentarSolicitud(
                "E-CRE-PRODUCTO-ID",
                "El identificador del producto de crédito no tiene el formato UUID requerido.",
                false);
        }

        if (request.MontoCentavos <= 0)
        {
            return FalloPresentarSolicitud(
                "E-CRE-MONTO-INVALIDO",
                "El monto solicitado debe ser mayor que cero.",
                false);
        }

        if (request.PlazoMeses <= 0)
        {
            return FalloPresentarSolicitud(
                "E-CRE-PLAZO-INVALIDO",
                "El plazo en meses debe ser mayor que cero.",
                false);
        }

        if (request.CapacidadPagoCentavos < 0)
        {
            return FalloPresentarSolicitud(
                "E-CRE-CAPACIDAD-PAGO",
                "La capacidad de pago no puede ser negativa.",
                false);
        }

        if (request.CantidadGarantes < 0)
        {
            return FalloPresentarSolicitud(
                "E-CRE-GARANTES-INVALIDO",
                "La cantidad de garantes propuestos no puede ser negativa.",
                false);
        }

        var comando = new PresentarSolicitudComando(
            comandoId,
            socioId,
            productoId,
            request.MontoCentavos,
            request.PlazoMeses,
            request.Destino,
            request.CapacidadPagoCentavos,
            string.IsNullOrWhiteSpace(request.UbicacionFisicaExpediente) ? null : request.UbicacionFisicaExpediente,
            request.CantidadGarantes,
            request.HasAntiguedadMinimaMeses ? request.AntiguedadMinimaMeses : null,
            request.HasMaxCreditosSimultaneos ? request.MaxCreditosSimultaneos : null);

        var respuesta = await _servicioRecibirSolicitud
            .PresentarSolicitudParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloPresentarSolicitud(
                respuesta.Error?.Codigo ?? "E-CRE-SOLICITUD",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la solicitud de crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new SolicitudCreditoRecibidaContrato
        {
            SolicitudId = datos.SolicitudId.ToString("D"),
            ExpedienteCreditoId = datos.ExpedienteCreditoId.ToString("D"),
            SocioId = datos.SocioId.ToString("D"),
            ProductoId = datos.ProductoId.ToString("D"),
            VersionManualId = datos.VersionManualId?.ToString("D") ?? string.Empty,
            VersionPoliticaId = datos.VersionPoliticaId?.ToString("D") ?? string.Empty,
            MontoCentavos = datos.MontoCentavos,
            PlazoMeses = datos.PlazoMeses,
            Destino = datos.Destino,
            CapacidadPagoCentavos = datos.CapacidadPagoCentavos,
            PctSobreActivosMillonesimas = datos.PctSobreActivosMillonesimas,
            SocioEsDignatario = datos.SocioEsDignatario,
            EstadoSolicitud = MapearEstadoSolicitudAContrato(datos.EstadoSolicitud),
            UbicacionFisicaExpediente = datos.UbicacionFisicaExpediente,
            EstadoExpediente = MapearEstadoExpedienteAContrato(datos.EstadoExpediente),
            AlertaConcentracionNoventaPorCiento = datos.AlertaConcentracionNoventaPorCiento,
            MensajeAlertaConcentracion = datos.MensajeAlertaConcentracion ?? string.Empty,
        };
        contrato.DocumentosPorEntregar.AddRange(datos.DocumentosPorEntregar.Select(MapearRequisitoAContrato));

        return new PresentarSolicitudCreditoRespuesta
        {
            Exito = true,
            Solicitud = contrato,
        };
    }

    /// <summary>Consulta el expediente de crédito, sus documentos adjuntos y sus faltantes.</summary>
    public override async Task<ConsultarExpedienteRespuesta> ConsultarExpediente(
        ConsultarExpedienteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloConsultarExpediente(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        var respuesta = await _servicio.ConsultarExpedienteParaServicio(solicitudId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultarExpediente(
                respuesta.Error?.Codigo ?? "E-CRE-CONSULTA",
                respuesta.Error?.Mensaje ?? "No se pudo consultar el expediente de crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var salida = new ConsultarExpedienteRespuesta
        {
            Exito = true,
            ExpedienteCreditoId = datos.ExpedienteCreditoId.ToString("D"),
            SolicitudId = datos.SolicitudId.ToString("D"),
            ProductoId = datos.ProductoId.ToString("D"),
            UbicacionFisica = datos.UbicacionFisica,
            Estado = MapearEstadoExpedienteAContrato(datos.Estado),
            FechaCierre = datos.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        };

        salida.DocumentosAdjuntos.AddRange(datos.DocumentosAdjuntos.Select(MapearDocumentoAdjuntoAContrato));
        salida.RequisitosAplicables.AddRange(datos.RequisitosAplicables.Select(MapearRequisitoAContrato));
        salida.DocumentosFaltantes.AddRange(datos.DocumentosFaltantes.Select(MapearRequisitoAContrato));
        return salida;
    }

    /// <summary>Archiva un documento habilitante, lo agrega al expediente y devuelve los faltantes.</summary>
    public override async Task<AdjuntarDocumentoRespuesta> AdjuntarDocumento(
        AdjuntarDocumentoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloAdjuntarDocumento(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloAdjuntarDocumento(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.RequisitoDocumentalId, out var requisitoId))
        {
            return FalloAdjuntarDocumento(
                "E-CRE-REQUISITO-ID",
                "El identificador del requisito documental no tiene el formato UUID requerido.",
                false);
        }

        var tipoDocumento = MapearTipoDocumentoATexto(request.TipoDocumento);
        if (tipoDocumento is null)
        {
            return FalloAdjuntarDocumento(
                "E-CRE-TIPO-DOCUMENTO",
                "Debe especificar un tipo de documento de crédito válido.",
                false);
        }

        if (request.Archivo is null)
        {
            return FalloAdjuntarDocumento(
                "E-CRE-ARCHIVO-REQUERIDO",
                "Debe adjuntar el archivo digital del documento habilitante.",
                false);
        }

        var clasificacion = MapearClasificacionATexto(request.Archivo.Clasificacion);
        if (clasificacion is null)
        {
            return FalloAdjuntarDocumento(
                "E-CMP-CLASIFICACION",
                "Debe especificar una clasificación documental válida para el archivo.",
                false);
        }

        if (!IntentarParsearUuid(request.Archivo.PoliticaRetencionId, out var politicaId))
        {
            return FalloAdjuntarDocumento(
                "E-CMP-POLITICA-RETENCION",
                "El identificador de la política de retención no tiene formato UUID válido.",
                false);
        }

        DateOnly? conservarHasta = null;
        if (!string.IsNullOrWhiteSpace(request.Archivo.ConservarHasta))
        {
            if (!IntentarParsearFecha(request.Archivo.ConservarHasta, out var fecha))
            {
                return FalloAdjuntarDocumento(
                    "E-CMP-FECHA-INVALIDA",
                    "La fecha conservar_hasta debe tener formato yyyy-MM-dd.",
                    false);
            }

            conservarHasta = fecha;
        }

        long? tamanoDeclarado = null;
        if (request.Archivo.HasTamanoBytesDeclarado)
        {
            if (request.Archivo.TamanoBytesDeclarado < 0)
            {
                return FalloAdjuntarDocumento(
                    "E-CMP-TAMANO-INCONSISTENTE",
                    "El tamaño declarado para el documento no puede ser negativo.",
                    false);
            }

            tamanoDeclarado = request.Archivo.TamanoBytesDeclarado;
        }

        var comando = new AdjuntarDocumentoComando(
            comandoId,
            solicitudId,
            requisitoId,
            tipoDocumento,
            new ArchivoDocumentoEntrada(
                request.Archivo.NombreArchivo,
                clasificacion,
                request.Archivo.Contenido.Memory,
                politicaId,
                string.IsNullOrWhiteSpace(request.Archivo.HuellaSha256Esperada) ? null : request.Archivo.HuellaSha256Esperada,
                tamanoDeclarado,
                conservarHasta));

        var respuesta = await _servicio.AdjuntarDocumentoParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloAdjuntarDocumento(
                respuesta.Error?.Codigo ?? "E-CRE-EXPEDIENTE",
                respuesta.Error?.Mensaje ?? "No se pudo adjuntar el documento al expediente de crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var documento = new DocumentoAdjuntadoContrato
        {
            DocumentoCreditoId = datos.DocumentoCreditoId.ToString("D"),
            ExpedienteCreditoId = datos.ExpedienteCreditoId.ToString("D"),
            SolicitudId = datos.SolicitudId.ToString("D"),
            RequisitoDocumentalId = datos.RequisitoDocumentalId.ToString("D"),
            TipoDocumento = MapearTipoDocumentoAContrato(datos.TipoDocumento),
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ArchivoId = datos.ArchivoId.ToString("D"),
            NombreArchivo = datos.NombreArchivo,
            HuellaSha256 = datos.HuellaSha256,
            TamanoBytes = datos.TamanoBytes,
            EstadoExpediente = MapearEstadoExpedienteAContrato(datos.EstadoExpediente),
            FechaCierreExpediente = datos.FechaCierreExpediente?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        };
        documento.DocumentosFaltantes.AddRange(datos.DocumentosFaltantes.Select(MapearRequisitoAContrato));

        return new AdjuntarDocumentoRespuesta
        {
            Exito = true,
            Documento = documento,
        };
    }

    /// <summary>Analiza la capacidad de pago de una solicitud con expediente completo.</summary>
    public override async Task<AnalizarCapacidadPagoRespuesta> AnalizarCapacidadPago(
        AnalizarCapacidadPagoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioAnalizarCapacidad is null)
        {
            return FalloAnalizarCapacidad(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de análisis de capacidad de pago no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloAnalizarCapacidad(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloAnalizarCapacidad(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        if (request.IngresosCentavos < 0 || request.GastosCentavos < 0 || request.DeudasMensualesCentavos < 0)
        {
            return FalloAnalizarCapacidad(
                "E-CRE-VALORES-NEGATIVOS",
                "Los ingresos, gastos y deudas mensuales deben ser mayores o iguales a cero.",
                false);
        }

        ConsultaBuroEntrada? consultaBuro = null;
        if (request.ConsultaBuro is { } buro)
        {
            if (!IntentarParsearFechaHoraUtc(buro.FechaUtc, out var fechaBuroUtc))
            {
                return FalloAnalizarCapacidad(
                    "E-CRE-BURO-FECHA",
                    "La fecha de consulta del buró debe tener formato ISO-8601 UTC.",
                    false);
            }

            Guid? consentimientoId = null;
            if (!string.IsNullOrWhiteSpace(buro.ConsentimientoId))
            {
                if (!IntentarParsearUuid(buro.ConsentimientoId, out var parsedConsentimiento))
                {
                    return FalloAnalizarCapacidad(
                        "E-CRE-BURO-CONSENTIMIENTO-ID",
                        "El identificador del consentimiento no tiene formato UUID válido.",
                        false);
                }

                consentimientoId = parsedConsentimiento;
            }

            Guid? archivoId = null;
            if (!string.IsNullOrWhiteSpace(buro.ArchivoId))
            {
                if (!IntentarParsearUuid(buro.ArchivoId, out var parsedArchivo))
                {
                    return FalloAnalizarCapacidad(
                        "E-CRE-BURO-ARCHIVO",
                        "El identificador del archivo de respaldo del buró no tiene formato UUID válido.",
                        false);
                }

                archivoId = parsedArchivo;
            }

            consultaBuro = new ConsultaBuroEntrada(
                buro.Buro,
                fechaBuroUtc,
                buro.Puntaje,
                buro.DeudaSistemaCentavos,
                buro.MaxDiasMora,
                consentimientoId,
                archivoId);
        }

        var comando = new AnalizarCapacidadPagoComando(
            comandoId,
            solicitudId,
            request.IngresosCentavos,
            request.GastosCentavos,
            request.DeudasMensualesCentavos,
            request.PuntajeCaracter,
            request.PuntajeCapacidad,
            request.PuntajeCapital,
            request.PuntajeColateral,
            request.PuntajeCondiciones,
            consultaBuro);

        var respuesta = await _servicioAnalizarCapacidad
            .AnalizarParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloAnalizarCapacidad(
                respuesta.Error?.Codigo ?? "E-CRE-ANALISIS",
                respuesta.Error?.Mensaje ?? "No se pudo registrar el análisis de capacidad de pago.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new AnalisisCapacidadPagoContrato
        {
            AnalisisId = datos.AnalisisId.ToString("D"),
            SolicitudId = datos.SolicitudId.ToString("D"),
            IngresosCentavos = datos.IngresosCentavos,
            GastosCentavos = datos.GastosCentavos,
            DeudasMensualesCentavos = datos.DeudasMensualesCentavos,
            CapacidadPagoCentavos = datos.CapacidadPagoCentavos,
            CuotaPropuestaCentavos = datos.CuotaPropuestaCentavos,
            RatioEndeudamientoMillonesimas = datos.RatioEndeudamientoMillonesimas,
            Sobreendeudado = datos.Sobreendeudado,
            PuntajeCaracter = datos.PuntajeCaracter,
            PuntajeCapacidad = datos.PuntajeCapacidad,
            PuntajeCapital = datos.PuntajeCapital,
            PuntajeColateral = datos.PuntajeColateral,
            PuntajeCondiciones = datos.PuntajeCondiciones,
            Recomendacion = MapearRecomendacionAContrato(datos.Recomendacion),
            SocioVinculado = datos.SocioVinculado,
            RequiereAprobacionVinculados = datos.RequiereAprobacionVinculados,
            EstadoSolicitud = MapearEstadoSolicitudAContrato(datos.EstadoSolicitud),
            AnalistaId = datos.AnalistaId.ToString("D"),
        };

        if (datos.ConsultaBuro is { } buroReg)
        {
            contrato.ConsultaBuro = new ConsultaBuroRegistradaContrato
            {
                ConsultaBuroId = buroReg.ConsultaBuroId.ToString("D"),
                Buro = buroReg.Buro,
                FechaUtc = buroReg.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                Puntaje = buroReg.Puntaje,
                DeudaSistemaCentavos = buroReg.DeudaSistemaCentavos,
                MaxDiasMora = buroReg.MaxDiasMora,
                ConsentimientoId = buroReg.ConsentimientoId.ToString("D"),
                ArchivoId = buroReg.ArchivoId?.ToString("D") ?? string.Empty,
            };
        }

        return new AnalizarCapacidadPagoRespuesta
        {
            Exito = true,
            Analisis = contrato,
        };
    }

    /// <summary>Registra el desistimiento expreso del socio sobre una solicitud de crédito.</summary>
    public override async Task<DesistirSolicitudCreditoRespuesta> DesistirSolicitudCredito(
        DesistirSolicitudCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioAnalizarCapacidad is null)
        {
            return FalloDesistirSolicitud(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de análisis de capacidad de pago no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloDesistirSolicitud(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloDesistirSolicitud(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        var comando = new DesistirSolicitudComando(comandoId, solicitudId, request.Motivo);
        var respuesta = await _servicioAnalizarCapacidad
            .DesistirParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloDesistirSolicitud(
                respuesta.Error?.Codigo ?? "E-CRE-DESISTIMIENTO",
                respuesta.Error?.Mensaje ?? "No se pudo desistir la solicitud de crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new DesistirSolicitudCreditoRespuesta
        {
            Exito = true,
            Solicitud = new SolicitudDesistidaContrato
            {
                SolicitudId = datos.SolicitudId.ToString("D"),
                EstadoSolicitud = MapearEstadoSolicitudAContrato(datos.EstadoSolicitud),
                Motivo = datos.Motivo,
            },
        };
    }

    /// <summary>Presenta la solicitud analizada al comité consultando nivel de aprobación y firmas requeridas.</summary>
    public override async Task<PresentarSolicitudAComiteRespuesta> PresentarSolicitudAComite(
        PresentarSolicitudAComiteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioResolverEnComite is null)
        {
            return FalloPresentarAComite(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de resolución de solicitudes en comité no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloPresentarAComite(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        var respuesta = await _servicioResolverEnComite
            .PresentarAComiteParaServicio(solicitudId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloPresentarAComite(
                respuesta.Error?.Codigo ?? "E-CRE-COMITE",
                respuesta.Error?.Mensaje ?? "No se pudo presentar la solicitud de crédito al comité.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new PresentarSolicitudAComiteRespuesta
        {
            Exito = true,
            Presentacion = new PresentacionComiteContrato
            {
                SolicitudId = datos.SolicitudId.ToString("D"),
                NivelId = datos.NivelId.ToString("D"),
                OrganoId = datos.OrganoId.ToString("D"),
                TipoOrgano = datos.TipoOrgano,
                FirmasRequeridas = datos.FirmasRequeridas,
                RiesgoEvaluado = datos.RiesgoEvaluado,
                MontoCentavos = datos.MontoCentavos,
                SocioVinculado = datos.SocioVinculado,
                Sobreendeudado = datos.Sobreendeudado,
                RecomendacionAnalisis = MapearRecomendacionAContrato(datos.RecomendacionAnalisis),
                ExpedienteCompleto = datos.ExpedienteCompleto,
            },
        };
    }

    /// <summary>Registra los votos y la resolución del comité sobre la solicitud de crédito.</summary>
    public override async Task<ResolverSolicitudEnComiteRespuesta> ResolverSolicitudEnComite(
        ResolverSolicitudEnComiteSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioResolverEnComite is null)
        {
            return FalloResolverEnComite(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de resolución de solicitudes en comité no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloResolverEnComite(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloResolverEnComite(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SesionId, out var sesionId))
        {
            return FalloResolverEnComite(
                "E-GOB-SESION-ID",
                "El identificador de la sesión del comité no tiene el formato UUID requerido.",
                false);
        }

        Guid? archivoActaId = null;
        if (!string.IsNullOrWhiteSpace(request.ArchivoActaId))
        {
            if (!IntentarParsearUuid(request.ArchivoActaId, out var parsedActa))
            {
                return FalloResolverEnComite(
                    "E-GOB-ACTA-REQUERIDA",
                    "El identificador del acta digital no tiene el formato UUID requerido.",
                    false);
            }

            archivoActaId = parsedActa;
        }

        var votos = new List<VotoComiteEntrada>(request.Votos.Count);
        foreach (var voto in request.Votos)
        {
            if (!IntentarParsearUuid(voto.DignatarioId, out var dignatarioId))
            {
                return FalloResolverEnComite(
                    "E-CRE-DIGNATARIO-ID",
                    "El identificador del dignatario votante no tiene el formato UUID requerido.",
                    false);
            }

            var decisionTexto = MapearDecisionVotoATexto(voto.Decision);
            if (decisionTexto is null)
            {
                return FalloResolverEnComite(
                    "E-CRE-DECISION-VOTO",
                    "Debe especificar una decisión válida para cada voto del comité.",
                    false);
            }

            votos.Add(new VotoComiteEntrada(dignatarioId, decisionTexto, voto.ConflictoInteres));
        }

        ExcepcionSobreendeudamientoEntrada? excepcion = null;
        if (request.ExcepcionSobreendeudamiento is { } exc)
        {
            excepcion = new ExcepcionSobreendeudamientoEntrada(
                exc.Justificacion,
                string.IsNullOrWhiteSpace(exc.PoliticaExceptuada) ? null : exc.PoliticaExceptuada);
        }

        var comando = new ResolverSolicitudEnComiteComando(
            comandoId,
            solicitudId,
            sesionId,
            request.NumeroResolucion,
            request.TextoResolucion,
            votos,
            request.Abstenciones,
            request.VotoSecreto,
            archivoActaId,
            string.IsNullOrWhiteSpace(request.MotivoNegacion) ? null : request.MotivoNegacion,
            excepcion);

        var respuesta = await _servicioResolverEnComite
            .ResolverParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloResolverEnComite(
                respuesta.Error?.Codigo ?? "E-CRE-COMITE",
                respuesta.Error?.Mensaje ?? "No se pudo resolver la solicitud de crédito en comité.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new ResolucionSolicitudComiteContrato
        {
            SolicitudId = datos.SolicitudId.ToString("D"),
            ResolucionId = datos.ResolucionId.ToString("D"),
            SesionId = datos.SesionId.ToString("D"),
            NivelId = datos.NivelId.ToString("D"),
            OrganoId = datos.OrganoId.ToString("D"),
            NumeroResolucion = datos.NumeroResolucion,
            EstadoSolicitud = MapearEstadoSolicitudAContrato(datos.EstadoSolicitud),
            FirmasRequeridas = datos.FirmasRequeridas,
            VotosFavor = datos.VotosFavor,
            VotosContra = datos.VotosContra,
            Abstenciones = datos.Abstenciones,
            MotivoNegacion = datos.MotivoNegacion ?? string.Empty,
            NotificacionSocio = datos.NotificacionSocio,
        };

        contrato.VotosRegistrados.AddRange(datos.VotosRegistrados.Select(static v => new VotoComiteRegistradoContrato
        {
            AprobacionCreditoId = v.AprobacionCreditoId.ToString("D"),
            DignatarioId = v.DignatarioId.ToString("D"),
            Decision = MapearDecisionVotoAContrato(v.Decision),
            FechaUtc = v.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ConflictoInteres = v.ConflictoInteres,
        }));

        if (datos.ExcepcionRegistrada is { } excReg)
        {
            contrato.ExcepcionRegistrada = new ExcepcionCreditoRegistradaContrato
            {
                ExcepcionId = excReg.ExcepcionId.ToString("D"),
                PoliticaExceptuada = excReg.PoliticaExceptuada,
                Justificacion = excReg.Justificacion,
                AprobadoPor = excReg.AprobadoPor.ToString("D"),
                ResolucionId = excReg.ResolucionId.ToString("D"),
            };
        }

        return new ResolverSolicitudEnComiteRespuesta
        {
            Exito = true,
            Resolucion = contrato,
        };
    }

    /// <summary>Resuelve una solicitud de crédito respaldada por una autorización externa registrada.</summary>
    public override async Task<ResolverSolicitudAutorizacionExternaRespuesta> ResolverSolicitudConAutorizacionExterna(
        ResolverSolicitudAutorizacionExternaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioResolverEnComite is null)
        {
            return new ResolverSolicitudAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearError(
                    "E-TEC-NO-CONFIGURADO",
                    "El servicio de resolución de solicitudes de crédito no está configurado.",
                    esTecnico: true),
            };
        }

        if (!Guid.TryParse(request.ComandoId?.Valor, out var comandoId) || comandoId == Guid.Empty)
        {
            return new ResolverSolicitudAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearError("E-COM-COMANDO-INVALIDO", "El identificador del comando es obligatorio.", esTecnico: false),
            };
        }

        if (!Guid.TryParse(request.SolicitudId, out var solicitudId) || solicitudId == Guid.Empty)
        {
            return new ResolverSolicitudAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearError("E-CRE-SOLICITUD-ID", "El identificador de la solicitud de crédito es obligatorio.", esTecnico: false),
            };
        }

        if (!Guid.TryParse(request.AutorizacionExternaId, out var autorizacionExternaId) || autorizacionExternaId == Guid.Empty)
        {
            return new ResolverSolicitudAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearError("E-AUT-ID", "El identificador de la autorización externa es obligatorio.", esTecnico: false),
            };
        }

        if (!request.HasAprobada)
        {
            return new ResolverSolicitudAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearError(
                    "E-CRE-DECISION-REQUERIDA",
                    "Debe especificar explícitamente si la solicitud es aprobada o negada.",
                    esTecnico: false),
            };
        }

        var comando = new ResolverSolicitudConAutorizacionExternaComando(
            comandoId,
            solicitudId,
            autorizacionExternaId,
            request.Aprobada,
            string.IsNullOrWhiteSpace(request.Observaciones) ? null : request.Observaciones);

        var respuesta = await _servicioResolverEnComite
            .ResolverConAutorizacionExternaParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ResolverSolicitudAutorizacionExternaRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.Error?.Codigo ?? "E-CRE-AUTORIZACION-EXTERNA",
                    respuesta.Error?.Mensaje ?? "No se pudo resolver la solicitud con autorización externa.",
                    respuesta.Error?.EsTecnico ?? false),
            };
        }

        var datos = respuesta.Datos;
        return new ResolverSolicitudAutorizacionExternaRespuesta
        {
            Exito = true,
            SolicitudId = datos.SolicitudId.ToString("D"),
            AutorizacionExternaId = datos.AutorizacionExternaId.ToString("D"),
            EstadoSolicitud = MapearEstadoSolicitudAContrato(datos.EstadoSolicitud),
            Observacion = datos.Observacion ?? string.Empty,
        };
    }

    /// <summary>Formaliza y concede un crédito aprobado con su tabla de amortización y pagaré en custodia.</summary>
    public override async Task<ConcederCreditoRespuesta> ConcederCredito(
        ConcederCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioConcederCredito is null)
        {
            return FalloConcederCredito(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de concesión de crédito no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloConcederCredito(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.SolicitudId, out var solicitudId))
        {
            return FalloConcederCredito(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito no tiene el formato UUID requerido.",
                false);
        }

        var metodoTexto = MapearMetodoAmortizacionATexto(request.MetodoAmortizacion);
        if (metodoTexto is null)
        {
            return FalloConcederCredito(
                "E-CRE-METODO-INVALIDO",
                "El método de amortización debe ser FRANCES o ALEMAN.",
                false);
        }

        Guid? archivoPagareId = null;
        if (!string.IsNullOrWhiteSpace(request.ArchivoPagareId))
        {
            if (!IntentarParsearUuid(request.ArchivoPagareId, out var parsedArchivo))
            {
                return FalloConcederCredito(
                    "E-CMP-ARCHIVO-ID",
                    "El identificador del archivo del pagaré no tiene el formato UUID requerido.",
                    false);
            }

            archivoPagareId = parsedArchivo;
        }

        DateOnly? fechaPrimerVencimiento = null;
        if (!string.IsNullOrWhiteSpace(request.FechaPrimerVencimiento))
        {
            if (!IntentarParsearFecha(request.FechaPrimerVencimiento, out var parsedFecha))
            {
                return FalloConcederCredito(
                    "E-CRE-FECHA-VENCIMIENTO",
                    "La fecha del primer vencimiento debe tener formato yyyy-MM-dd.",
                    false);
            }

            fechaPrimerVencimiento = parsedFecha;
        }

        if (request.CargosInicialesCentavos < 0)
        {
            return FalloConcederCredito(
                "E-CRE-CARGOS-INVALIDOS",
                "Los cargos iniciales no pueden ser negativos.",
                false);
        }

        var garantes = new List<GaranteCreditoEntrada>(request.Garantes.Count);
        foreach (var g in request.Garantes)
        {
            if (!IntentarParsearUuid(g.SocioGaranteId, out var socioGaranteId))
            {
                return FalloConcederCredito(
                    "E-CRE-GARANTE-ID",
                    "El identificador del socio garante no tiene el formato UUID requerido.",
                    false);
            }

            garantes.Add(new GaranteCreditoEntrada(socioGaranteId, g.PctBloqueoMillonesimas));
        }

        var comando = new ConcederCreditoComando(
            comandoId,
            solicitudId,
            metodoTexto,
            request.NumeroPagare,
            request.CustodioPagare,
            request.ParroquiaDestinoId,
            string.IsNullOrWhiteSpace(request.NumeroOperacion) ? null : request.NumeroOperacion,
            string.IsNullOrWhiteSpace(request.TipoTitulo) ? null : request.TipoTitulo,
            archivoPagareId,
            fechaPrimerVencimiento,
            request.CargosInicialesCentavos,
            string.IsNullOrWhiteSpace(request.DestinoFinanciero) ? null : request.DestinoFinanciero,
            string.IsNullOrWhiteSpace(request.ActividadDestino) ? null : request.ActividadDestino,
            string.IsNullOrWhiteSpace(request.PeriodicidadPago) ? null : request.PeriodicidadPago,
            string.IsNullOrWhiteSpace(request.TipoOrigen) ? null : request.TipoOrigen,
            string.IsNullOrWhiteSpace(request.OrigenOperacion) ? null : request.OrigenOperacion,
            string.IsNullOrWhiteSpace(request.TipoOperacion) ? null : request.TipoOperacion,
            string.IsNullOrWhiteSpace(request.CondicionMujerEmprendedora) ? null : request.CondicionMujerEmprendedora,
            string.IsNullOrWhiteSpace(request.ClaseGarantia) ? null : request.ClaseGarantia,
            string.IsNullOrWhiteSpace(request.CausalVinculacion) ? null : request.CausalVinculacion,
            garantes);

        var respuesta = await _servicioConcederCredito
            .ConcederParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConcederCredito(
                respuesta.Error?.Codigo ?? "E-CRE-CONCESION",
                respuesta.Error?.Mensaje ?? "No se pudo conceder el crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var contrato = new CreditoConcedidoContrato
        {
            CreditoId = datos.CreditoId.ToString("D"),
            SolicitudId = datos.SolicitudId.ToString("D"),
            SocioId = datos.SocioId.ToString("D"),
            ProductoId = datos.ProductoId.ToString("D"),
            NumeroOperacion = datos.NumeroOperacion,
            MontoCentavos = datos.MontoCentavos,
            RetencionEncajeCentavos = datos.RetencionEncajeCentavos,
            CargosInicialesCentavos = datos.CargosInicialesCentavos,
            FlujoNetoEntregadoCentavos = datos.FlujoNetoEntregadoCentavos,
            NumeroCuotas = datos.NumeroCuotas,
            MetodoAmortizacion = MapearMetodoAmortizacionAContrato(datos.MetodoAmortizacion),
            BaseDiasAnio = datos.BaseDiasAnio,
            TasaNominalAnualMillonesimas = datos.TasaNominalAnualMillonesimas,
            TasaEfectivaAnualMillonesimas = datos.TasaEfectivaAnualMillonesimas,
            TasaMaximaSegmentoVigenteMillonesimas = datos.TasaMaximaSegmentoVigenteMillonesimas,
            FechaConcesion = datos.FechaConcesion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaVencimiento = datos.FechaVencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Estado = datos.Estado,
            EstadoCartera = datos.EstadoCartera,
            TituloId = datos.TituloId.ToString("D"),
            TipoTitulo = datos.TipoTitulo,
            NumeroPagare = datos.NumeroPagare,
            CustodioPagare = datos.CustodioPagare,
            FechaSuscripcionPagare = datos.FechaSuscripcionPagare.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ArchivoPagareId = datos.ArchivoPagareId?.ToString("D") ?? string.Empty,
            CondicionesSocio = datos.CondicionesSocio,
        };

        contrato.TablaAmortizacion.AddRange(datos.TablaAmortizacion.Select(static c => new CuotaCreditoContrato
        {
            CuotaId = c.CuotaId.ToString("D"),
            Numero = c.Numero,
            Vencimiento = c.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DiasPeriodo = c.DiasPeriodo,
            CapitalCentavos = c.CapitalCentavos,
            InteresCentavos = c.InteresCentavos,
            TotalCuotaCentavos = c.TotalCuotaCentavos,
            SaldoCapitalDespuesCentavos = c.SaldoCapitalDespuesCentavos,
            Estado = c.Estado,
        }));

        contrato.Garantes.AddRange(datos.Garantes.Select(static g => new GaranteCreditoRegistradoContrato
        {
            GaranteId = g.GaranteId.ToString("D"),
            SocioGaranteId = g.SocioGaranteId.ToString("D"),
            PctBloqueoMillonesimas = g.PctBloqueoMillonesimas,
        }));

        return new ConcederCreditoRespuesta
        {
            Exito = true,
            Credito = contrato,
        };
    }

    /// <summary>Desembolsa un crédito concedido aplicando tasa máxima vigente, control RESU/PLA, R-01 y R-03.</summary>
    public override async Task<DesembolsarCreditoRespuesta> DesembolsarCredito(
        DesembolsarCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioDesembolsarCredito is null)
        {
            return FalloDesembolsarCredito(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de desembolso de crédito no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloDesembolsarCredito(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloDesembolsarCredito(
                "E-CRE-CREDITO-ID",
                "El identificador del crédito no tiene el formato UUID requerido.",
                false);
        }

        var canalTexto = MapearCanalDesembolsoATexto(request.CanalDesembolso);
        if (canalTexto is null)
        {
            return FalloDesembolsarCredito(
                "E-CRE-CANAL-DESEMBOLSO",
                "Debe especificar un canal de desembolso válido.",
                false);
        }

        if (!IntentarParsearUuidOpcional(request.CuentaAhorroId, out var cuentaAhorroId))
        {
            return FalloDesembolsarCredito(
                "E-AHO-CUENTA-ID",
                "El identificador de la cuenta de ahorro no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuidOpcional(request.TurnoId, out var turnoId))
        {
            return FalloDesembolsarCredito(
                "E-TES-TURNO-ID",
                "El identificador del turno de caja no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuidOpcional(request.CuentaInstitucionalId, out var cuentaInstitucionalId))
        {
            return FalloDesembolsarCredito(
                "E-TES-CUENTA-INST-ID",
                "El identificador de la cuenta institucional no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuidOpcional(request.SolicitudAprobacionId, out var solicitudAprobacionId))
        {
            return FalloDesembolsarCredito(
                "E-TES-013",
                "El identificador de la solicitud de aprobación no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuidOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return FalloDesembolsarCredito(
                "E-TES-013",
                "El identificador del supervisor aprobador no tiene el formato UUID requerido.",
                false);
        }

        if (request.OtrosDescuentosCentavos < 0 || request.MontoAdicionalNovacionCentavos < 0)
        {
            return FalloDesembolsarCredito(
                "E-CRE-DESCUENTOS-INVALIDOS",
                "Los descuentos y montos adicionales no pueden ser negativos.",
                false);
        }

        SICAFIN.Aplicacion.PrevencionLavado.DatosFormularioLicitudEntrada? formularioLicitud = null;
        if (request.FormularioLicitud is { } form)
        {
            if (!IntentarParsearUuidOpcional(form.ArchivoId, out var archivoLicitudId))
            {
                return FalloDesembolsarCredito(
                    "E-CMP-ARCHIVO-ID",
                    "El identificador del archivo del formulario de licitud no tiene el formato UUID requerido.",
                    false);
            }

            formularioLicitud = new SICAFIN.Aplicacion.PrevencionLavado.DatosFormularioLicitudEntrada(
                form.BeneficiarioFinal,
                form.OrigenFondos,
                form.DestinoFondos,
                form.Forma,
                archivoLicitudId);
        }

        var comando = new DesembolsarCreditoComando(
            comandoId,
            creditoId,
            canalTexto,
            cuentaAhorroId,
            turnoId,
            cuentaInstitucionalId,
            string.IsNullOrWhiteSpace(request.EvidenciaOrdenPago) ? null : request.EvidenciaOrdenPago,
            request.OtrosDescuentosCentavos,
            request.MontoAdicionalNovacionCentavos,
            solicitudAprobacionId,
            aprobadoPor,
            string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
            formularioLicitud);

        var respuesta = await _servicioDesembolsarCredito
            .DesembolsarParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloDesembolsarCredito(
                respuesta.Error?.Codigo ?? "E-CRE-DESEMBOLSO",
                respuesta.Error?.Mensaje ?? "No se pudo desembolsar el crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var d = respuesta.Datos;
        return new DesembolsarCreditoRespuesta
        {
            Exito = true,
            Desembolso = new DesembolsoCreditoContrato
            {
                PendienteDobleFirma = d.PendienteDobleFirma,
                SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
                IntencionFinancieraId = d.IntencionFinancieraId?.ToString("D") ?? string.Empty,
                CreditoId = d.CreditoId.ToString("D"),
                DesembolsoId = d.DesembolsoId?.ToString("D") ?? string.Empty,
                TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
                Comprobante = d.Comprobante ?? string.Empty,
                AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
                NumeroAsiento = d.NumeroAsiento ?? string.Empty,
                CuentaAhorroId = d.CuentaAhorroId.ToString("D"),
                NumeroCuenta = d.NumeroCuenta,
                MovimientoAhorroId = d.MovimientoAhorroId?.ToString("D") ?? string.Empty,
                MovimientoBancarioId = d.MovimientoBancarioId?.ToString("D") ?? string.Empty,
                CuentaInstitucionalId = d.CuentaInstitucionalId?.ToString("D") ?? string.Empty,
                EvidenciaOrdenPago = d.EvidenciaOrdenPago ?? string.Empty,
                AlertaLavadoId = d.AlertaLavadoId?.ToString("D") ?? string.Empty,
                FormularioLicitudId = d.FormularioLicitudId?.ToString("D") ?? string.Empty,
                CanalDesembolso = MapearCanalDesembolsoAContrato(d.CanalDesembolso),
                EstadoCredito = d.EstadoCredito,
                FechaDesembolso = d.FechaDesembolso?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                TasaMaximaAplicadaMillonesimas = d.TasaMaximaAplicadaMillonesimas ?? 0L,
                ValorBrutoCentavos = d.ValorBrutoCentavos,
                PctRetencionReservaMillonesimas = d.PctRetencionReservaMillonesimas,
                ValorRetenidoReservaCentavos = d.ValorRetenidoReservaCentavos,
                OtrosDescuentosCentavos = d.OtrosDescuentosCentavos,
                ValorNetoCentavos = d.ValorNetoCentavos,
                SaldoCapitalCentavos = d.SaldoCapitalCentavos,
                SaldoCuentaResultanteCentavos = d.SaldoCuentaResultanteCentavos,
            },
        };
    }

    /// <summary>Anula un crédito concedido antes del desembolso liberando el ahorro bloqueado de garantes.</summary>
    public override async Task<AnularCreditoConcedidoRespuesta> AnularCreditoConcedido(
        AnularCreditoConcedidoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioDesembolsarCredito is null)
        {
            return FalloAnularCredito(
                "E-CRE-SERVICIO-NO-DISPONIBLE",
                "El servicio de desembolso de crédito no está configurado.",
                true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloAnularCredito(
                "E-COM-COMANDO-ID",
                "El identificador del comando no tiene el formato UUID requerido.",
                false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloAnularCredito(
                "E-CRE-CREDITO-ID",
                "El identificador del crédito no tiene el formato UUID requerido.",
                false);
        }

        var comando = new AnularCreditoConcedidoComando(comandoId, creditoId, request.Motivo);
        var respuesta = await _servicioDesembolsarCredito
            .AnularCreditoParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloAnularCredito(
                respuesta.Error?.Codigo ?? "E-CRE-ANULACION",
                respuesta.Error?.Mensaje ?? "No se pudo anular el crédito concedido.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var d = respuesta.Datos;
        var contrato = new CreditoAnuladoContrato
        {
            CreditoId = d.CreditoId.ToString("D"),
            NumeroOperacion = d.NumeroOperacion,
            EstadoCredito = d.EstadoCredito,
            FechaAnulacion = d.FechaAnulacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Motivo = d.Motivo,
            BloqueosLiberados = d.BloqueosLiberados,
            MontoBloqueosLiberadosCentavos = d.MontoBloqueosLiberadosCentavos,
        };
        contrato.BloqueosLiberadosIds.AddRange(d.BloqueosLiberadosIds.Select(static id => id.ToString("D")));

        return new AnularCreditoConcedidoRespuesta
        {
            Exito = true,
            Credito = contrato,
        };
    }

    private static RequisitoDocumentalContrato MapearRequisitoAContrato(RequisitoDocumentalDto r) =>
        new()
        {
            RequisitoDocumentalId = r.RequisitoDocumentalId.ToString("D"),
            ProductoId = r.ProductoId.ToString("D"),
            Documento = r.Documento,
            Obligatorio = r.Obligatorio,
            AplicaGarante = r.AplicaGarante,
        };

    private static DocumentoExpedienteContrato MapearDocumentoAdjuntoAContrato(DocumentoExpedienteDto d) =>
        new()
        {
            DocumentoCreditoId = d.DocumentoCreditoId.ToString("D"),
            RequisitoDocumentalId = d.RequisitoDocumentalId.ToString("D"),
            TipoDocumento = MapearTipoDocumentoAContrato(d.TipoDocumento),
            ArchivoId = d.ArchivoId.ToString("D"),
            NombreArchivo = d.NombreArchivo,
            HuellaSha256 = d.HuellaSha256,
            TamanoBytes = d.TamanoBytes,
            Fecha = d.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };

    private static bool IntentarParsearUuid(string? texto, out Guid valor)
    {
        if (Guid.TryParseExact(texto?.Trim(), "D", out var parsed) && parsed != Guid.Empty)
        {
            valor = parsed;
            return true;
        }

        valor = Guid.Empty;
        return false;
    }

    private static bool IntentarParsearFecha(string? texto, out DateOnly valor) =>
        DateOnly.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out valor);

    private static bool IntentarParsearFechaHoraUtc(string? texto, out DateTimeOffset valor)
    {
        var limpio = texto?.Trim();
        if (!string.IsNullOrEmpty(limpio)
            && limpio.EndsWith('Z')
            && DateTimeOffset.TryParse(
                limpio,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed))
        {
            valor = parsed;
            return true;
        }

        valor = default;
        return false;
    }

    private static RecomendacionAnalisisContrato MapearRecomendacionAContrato(string recomendacion) => recomendacion switch
    {
        "APROBAR" => RecomendacionAnalisisContrato.RecomendacionAnalisisAprobar,
        "NEGAR" => RecomendacionAnalisisContrato.RecomendacionAnalisisNegar,
        "APROBAR_CON_CONDICIONES" => RecomendacionAnalisisContrato.RecomendacionAnalisisAprobarConCondiciones,
        _ => RecomendacionAnalisisContrato.RecomendacionAnalisisNoEspecificada,
    };

    private static AnalizarCapacidadPagoRespuesta FalloAnalizarCapacidad(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static DesistirSolicitudCreditoRespuesta FalloDesistirSolicitud(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static PresentarSolicitudAComiteRespuesta FalloPresentarAComite(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static ResolverSolicitudEnComiteRespuesta FalloResolverEnComite(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static ConcederCreditoRespuesta FalloConcederCredito(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static string? MapearMetodoAmortizacionATexto(MetodoAmortizacionContrato metodo) => metodo switch
    {
        MetodoAmortizacionContrato.MetodoAmortizacionFrances => "FRANCES",
        MetodoAmortizacionContrato.MetodoAmortizacionAleman => "ALEMAN",
        _ => null,
    };

    private static MetodoAmortizacionContrato MapearMetodoAmortizacionAContrato(string metodo) => metodo switch
    {
        "FRANCES" => MetodoAmortizacionContrato.MetodoAmortizacionFrances,
        "ALEMAN" => MetodoAmortizacionContrato.MetodoAmortizacionAleman,
        _ => MetodoAmortizacionContrato.MetodoAmortizacionNoEspecificado,
    };

    private static string? MapearDecisionVotoATexto(DecisionVotoComiteContrato decision) => decision switch
    {
        DecisionVotoComiteContrato.DecisionVotoComiteAprueba => "APRUEBA",
        DecisionVotoComiteContrato.DecisionVotoComiteNiega => "NIEGA",
        DecisionVotoComiteContrato.DecisionVotoComiteCondiciona => "CONDICIONA",
        _ => null,
    };

    private static DecisionVotoComiteContrato MapearDecisionVotoAContrato(string decision) => decision switch
    {
        "APRUEBA" => DecisionVotoComiteContrato.DecisionVotoComiteAprueba,
        "NIEGA" => DecisionVotoComiteContrato.DecisionVotoComiteNiega,
        "CONDICIONA" => DecisionVotoComiteContrato.DecisionVotoComiteCondiciona,
        _ => DecisionVotoComiteContrato.DecisionVotoComiteNoEspecificada,
    };

    private static string? MapearTipoDocumentoATexto(TipoDocumentoCreditoContrato tipo) => tipo switch
    {
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoSolicitud => "SOLICITUD",
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoContrato => "CONTRATO",
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoPagare => "PAGARE",
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoTabla => "TABLA",
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoAvaluo => "AVALUO",
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoBuro => "BURO",
        TipoDocumentoCreditoContrato.TipoDocumentoCreditoActa => "ACTA",
        _ => null,
    };

    private static TipoDocumentoCreditoContrato MapearTipoDocumentoAContrato(string tipo) => tipo switch
    {
        "SOLICITUD" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoSolicitud,
        "CONTRATO" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoContrato,
        "PAGARE" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoPagare,
        "TABLA" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoTabla,
        "AVALUO" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoAvaluo,
        "BURO" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoBuro,
        "ACTA" => TipoDocumentoCreditoContrato.TipoDocumentoCreditoActa,
        _ => TipoDocumentoCreditoContrato.TipoDocumentoCreditoNoEspecificado,
    };

    private static EstadoExpedienteCreditoContrato MapearEstadoExpedienteAContrato(string estado) => estado switch
    {
        "INCOMPLETO" => EstadoExpedienteCreditoContrato.EstadoExpedienteCreditoIncompleto,
        "COMPLETO" => EstadoExpedienteCreditoContrato.EstadoExpedienteCreditoCompleto,
        _ => EstadoExpedienteCreditoContrato.EstadoExpedienteCreditoNoEspecificado,
    };

    private static EstadoSolicitudCreditoContrato MapearEstadoSolicitudAContrato(string estado) => estado switch
    {
        "INGRESADA" => EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoIngresada,
        "EN_ANALISIS" => EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoEnAnalisis,
        "APROBADA" => EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoAprobada,
        "NEGADA" => EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoNegada,
        "DESISTIDA" => EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoDesistida,
        _ => EstadoSolicitudCreditoContrato.EstadoSolicitudCreditoNoEspecificado,
    };

    private static PresentarSolicitudCreditoRespuesta FalloPresentarSolicitud(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static string? MapearClasificacionATexto(ClasificacionDocumentoCreditoContrato clasificacion) => clasificacion switch
    {
        ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoPublica => "PUBLICA",
        ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoInterna => "INTERNA",
        ClasificacionDocumentoCreditoContrato.ClasificacionDocumentoCreditoConfidencial => "CONFIDENCIAL",
        _ => null,
    };

    private static ConsultarExpedienteRespuesta FalloConsultarExpediente(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static AdjuntarDocumentoRespuesta FalloAdjuntarDocumento(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static bool IntentarParsearUuidOpcional(string? texto, out Guid? valor)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            return true;
        }

        if (IntentarParsearUuid(texto, out var parsed))
        {
            valor = parsed;
            return true;
        }

        valor = null;
        return false;
    }

    private static string? MapearCanalDesembolsoATexto(CanalDesembolsoContrato canal) => canal switch
    {
        CanalDesembolsoContrato.CanalDesembolsoNoEspecificado => "CUENTA_AHORRO",
        CanalDesembolsoContrato.CanalDesembolsoCuentaAhorro => "CUENTA_AHORRO",
        CanalDesembolsoContrato.CanalDesembolsoOrdenPago => "ORDEN_PAGO",
        CanalDesembolsoContrato.CanalDesembolsoEfectivo => "EFECTIVO",
        _ => null,
    };

    private static CanalDesembolsoContrato MapearCanalDesembolsoAContrato(string canal) => canal switch
    {
        "CUENTA_AHORRO" => CanalDesembolsoContrato.CanalDesembolsoCuentaAhorro,
        "ORDEN_PAGO" => CanalDesembolsoContrato.CanalDesembolsoOrdenPago,
        "EFECTIVO" => CanalDesembolsoContrato.CanalDesembolsoEfectivo,
        _ => CanalDesembolsoContrato.CanalDesembolsoNoEspecificado,
    };

    private static DesembolsarCreditoRespuesta FalloDesembolsarCredito(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static AnularCreditoConcedidoRespuesta FalloAnularCredito(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static Contratos.Comun.Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };
}
