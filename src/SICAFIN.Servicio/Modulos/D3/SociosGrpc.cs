using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Aplicacion.D3;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D3;

namespace SICAFIN.Servicio.Modulos.D3;

/// <summary>
/// Adaptador gRPC del módulo D3 Socios (<c>SCRUM-40 / CU-D3.2</c>); valida la sintaxis de transporte
/// y delega la lógica transaccional en <see cref="ServicioRegistrarConsentimientoDeDatos"/>.
/// </summary>
public sealed class SociosGrpc(
    ServicioRegistrarConsentimientoDeDatos servicioConsentimientos) : ServicioSocios.ServicioSociosBase
{
    /// <summary>Registra el otorgamiento de consentimiento con respaldo digital firmado (CA-1).</summary>
    public override Task<ConsentimientoDatosRespuesta> OtorgarConsentimiento(
        OtorgarConsentimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        return EjecutarAsync(
            request.ComandoId?.Valor,
            request.PersonaId,
            request.Respaldo,
            (comandoId, personaId, respaldo) => servicioConsentimientos.OtorgarConsentimientoParaServicio(
                new OtorgarConsentimientoComando(comandoId, personaId, request.Finalidad, respaldo),
                context.CancellationToken));
    }

    /// <summary>Registra una revocatoria inmutable sin eliminar el otorgamiento previo (CA-2).</summary>
    public override Task<ConsentimientoDatosRespuesta> RevocarConsentimiento(
        RevocarConsentimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        return EjecutarAsync(
            request.ComandoId?.Valor,
            request.PersonaId,
            request.Respaldo,
            (comandoId, personaId, respaldo) => servicioConsentimientos.RevocarConsentimientoParaServicio(
                new RevocarConsentimientoComando(comandoId, personaId, request.Finalidad, respaldo),
                context.CancellationToken));
    }

    /// <summary>Consulta el historial cronológico de consentimientos de una persona (CA-1, CA-2).</summary>
    public override async Task<ConsultarConsentimientosRespuesta> ConsultarConsentimientos(
        ConsultarConsentimientosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.PersonaId?.Trim(), "D", out var personaId))
        {
            return new ConsultarConsentimientosRespuesta
            {
                Exito = false,
                Error = CrearError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false),
            };
        }

        var respuesta = await servicioConsentimientos
            .ConsultarConsentimientosPorPersonaParaServicio(personaId, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito)
        {
            return new ConsultarConsentimientosRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.CodigoError ?? "E-PER-CONSENTIMIENTO",
                    respuesta.MensajeError ?? "No se pudo consultar el historial de consentimientos.",
                    respuesta.EsErrorTecnico),
            };
        }

        var salida = new ConsultarConsentimientosRespuesta { Exito = true };
        foreach (var item in respuesta.Consentimientos)
        {
            salida.Consentimientos.Add(new ConsentimientoResumen
            {
                ConsentimientoId = item.ConsentimientoId.ToString("D"),
                PersonaId = item.PersonaId.ToString("D"),
                Finalidad = item.Finalidad,
                Otorgado = item.Otorgado,
                FechaUtc = item.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                ArchivoId = item.ArchivoId?.ToString("D") ?? string.Empty,
                NombreArchivo = item.NombreArchivo ?? string.Empty,
                Huella = item.Huella ?? string.Empty,
                TamanoBytes = item.TamanoBytes ?? 0,
            });
        }

        return salida;
    }

    /// <summary>Recupera el respaldo digital firmado asociado a un consentimiento.</summary>
    public override async Task<ObtenerRespaldoConsentimientoRespuesta> ObtenerRespaldoConsentimiento(
        ObtenerRespaldoConsentimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ConsentimientoId?.Trim(), "D", out var consentimientoId))
        {
            return new ObtenerRespaldoConsentimientoRespuesta
            {
                Exito = false,
                Error = CrearError("E-PER-CONSENTIMIENTO-ID", "El identificador del consentimiento no tiene el formato UUID requerido.", esTecnico: false),
            };
        }

        var respuesta = await servicioConsentimientos
            .ObtenerRespaldoConsentimientoParaServicio(consentimientoId, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Respaldo is null)
        {
            return new ObtenerRespaldoConsentimientoRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.CodigoError ?? "E-CMP-RESPALDO-NO-DISPONIBLE",
                    respuesta.MensajeError ?? "No se pudo recuperar el respaldo digital firmado.",
                    respuesta.EsErrorTecnico),
            };
        }

        var r = respuesta.Respaldo;
        return new ObtenerRespaldoConsentimientoRespuesta
        {
            Exito = true,
            ArchivoId = r.ArchivoId.ToString("D"),
            Nombre = r.Nombre,
            TipoDocumental = r.TipoDocumental,
            Clasificacion = r.Clasificacion,
            Huella = r.Huella,
            TamanoBytes = r.TamanoBytes,
            Contenido = ByteString.CopyFrom(r.Contenido),
        };
    }

    private static async Task<ConsentimientoDatosRespuesta> EjecutarAsync(
        string? comandoIdTexto,
        string? personaIdTexto,
        ArchivoRespaldoSolicitud? respaldoProto,
        Func<Guid, Guid, DatosArchivoRespaldo?, Task<RespuestaConsentimientoDatos>> invocacion)
    {
        if (!Guid.TryParseExact(comandoIdTexto?.Trim(), "D", out var comandoId))
        {
            return RespuestaError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(personaIdTexto?.Trim(), "D", out var personaId))
        {
            return RespuestaError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false);
        }

        DatosArchivoRespaldo? respaldo = null;
        if (respaldoProto is not null)
        {
            if (!Guid.TryParseExact(respaldoProto.PoliticaRetencionId?.Trim(), "D", out var politicaId))
            {
                return RespuestaError("E-CMP-POLITICA-RETENCION", "La política de retención documental no tiene el formato UUID requerido.", esTecnico: false);
            }

            DateOnly? conservarHasta = null;
            if (!string.IsNullOrWhiteSpace(respaldoProto.ConservarHasta))
            {
                if (!DateOnly.TryParseExact(
                        respaldoProto.ConservarHasta.Trim(),
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var fecha))
                {
                    return RespuestaError("E-CMP-FECHA-INVALIDA", "La fecha de conservación debe expresarse en formato AAAA-MM-DD.", esTecnico: false);
                }

                conservarHasta = fecha;
            }

            respaldo = new DatosArchivoRespaldo(
                respaldoProto.Nombre,
                respaldoProto.TipoDocumental,
                respaldoProto.Clasificacion,
                respaldoProto.Huella,
                respaldoProto.TamanoBytes,
                politicaId,
                conservarHasta,
                respaldoProto.Contenido.IsEmpty ? null : respaldoProto.Contenido.Memory);
        }

        var resultado = await invocacion(comandoId, personaId, respaldo).ConfigureAwait(false);
        if (!resultado.Exito || resultado.Registro is null)
        {
            return RespuestaError(
                resultado.CodigoError ?? "E-PER-CONSENTIMIENTO",
                resultado.MensajeError ?? "No se pudo registrar el consentimiento de datos.",
                resultado.EsErrorTecnico);
        }

        var registro = resultado.Registro;
        return new ConsentimientoDatosRespuesta
        {
            Exito = true,
            ConsentimientoId = registro.ConsentimientoId.ToString("D"),
            PersonaId = registro.PersonaId.ToString("D"),
            Finalidad = registro.Finalidad,
            Otorgado = registro.Otorgado,
            FechaUtc = registro.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ArchivoId = registro.ArchivoId?.ToString("D") ?? string.Empty,
        };
    }

    private static ConsentimientoDatosRespuesta RespuestaError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };
}
