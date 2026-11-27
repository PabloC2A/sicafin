using System.Globalization;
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
                conservarHasta);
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
            Error = new Error
            {
                Codigo = codigo,
                Mensaje = mensaje,
                Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
            },
        };
}
