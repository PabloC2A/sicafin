using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D5;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D5;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D5;

/// <summary>
/// Adaptador gRPC del módulo D5 Originación de crédito (<c>SCRUM-67 / CU-D5.1</c>, <c>SCRUM-68 / CU-D5.2</c>
/// y <c>SCRUM-69 / CU-D5.3</c>); valida sintaxis estricta de transporte y delega la lógica transaccional en
/// la capa de Aplicación.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class CreditoGrpc(
    ServicioCompletarExpedienteDeCredito servicio,
    ServicioRecibirSolicitudDeCredito? servicioRecibirSolicitud = null,
    ServicioAnalizarCapacidadDePago? servicioAnalizarCapacidad = null)
    : ServicioCredito.ServicioCreditoBase
{
    private readonly ServicioCompletarExpedienteDeCredito _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

    private readonly ServicioRecibirSolicitudDeCredito? _servicioRecibirSolicitud = servicioRecibirSolicitud;

    private readonly ServicioAnalizarCapacidadDePago? _servicioAnalizarCapacidad = servicioAnalizarCapacidad;

    /// <summary>Recibe una solicitud de crédito, abre su expediente y devuelve los documentos por entregar (<c>CU-D5.1</c>).</summary>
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
            VersionManualId = datos.VersionManualId.ToString("D"),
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

    /// <summary>Consulta el expediente de crédito, sus documentos adjuntos y sus faltantes (<c>CU-D5.2</c>).</summary>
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

    /// <summary>Archiva un documento habilitante, lo agrega al expediente y devuelve los faltantes (<c>CU-D5.2</c>).</summary>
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

    /// <summary>Analiza la capacidad de pago de una solicitud con expediente completo (<c>CU-D5.3</c>).</summary>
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

    /// <summary>Registra el desistimiento expreso del socio sobre una solicitud de crédito (<c>CU-D5.3 CA-4</c>).</summary>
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

    private static Contratos.Comun.Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };
}
