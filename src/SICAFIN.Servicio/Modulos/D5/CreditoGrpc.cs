using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D5;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D5;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D5;

/// <summary>
/// Adaptador gRPC del módulo D5 Originación de crédito (<c>SCRUM-68 / CU-D5.2</c>);
/// valida sintaxis estricta de transporte y delega la lógica transaccional en la capa de Aplicación.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class CreditoGrpc(ServicioCompletarExpedienteDeCredito servicio)
    : ServicioCredito.ServicioCreditoBase
{
    private readonly ServicioCompletarExpedienteDeCredito _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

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
