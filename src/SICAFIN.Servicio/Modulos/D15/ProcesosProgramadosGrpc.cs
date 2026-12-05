using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D15;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D15;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D15;

/// <summary>Adaptador gRPC de <c>CU-D15.7 Sellar bitácora</c> (<c>SCRUM-61</c>).</summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class ProcesosProgramadosGrpc(ServicioSellarBitacora servicio)
    : ServicioProcesosProgramados.ServicioProcesosProgramadosBase
{
    /// <inheritdoc />
    public override async Task<SellarBitacoraRespuesta> SellarBitacora(
        SellarBitacoraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarSello("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!IntentarParsearFechaOpcional(request.Fecha, out var fecha))
        {
            return RechazarSello("E-AUD-SELLO-FECHA", "La fecha del sello debe usar el formato AAAA-MM-DD.");
        }

        if (!IntentarParsearGuidOpcional(request.PoliticaRetencionId, out var politicaId))
        {
            return RechazarSello("E-CMP-POLITICA-RETENCION", "La política de retención indicada no tiene formato UUID válido.");
        }

        long? eventoDesde = request.HasEventoDesde ? request.EventoDesde : null;
        long? eventoHasta = request.HasEventoHasta ? request.EventoHasta : null;

        var respuesta = await servicio.SellarDia(
            new SellarBitacoraComando(comandoId, fecha, eventoDesde, eventoHasta, politicaId),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return RechazarSello(
                respuesta.Error.Codigo,
                respuesta.Error.Mensaje,
                respuesta.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var sello = respuesta.Datos!;
        return new SellarBitacoraRespuesta
        {
            Exito = true,
            Sello = new SelloBitacoraDatos
            {
                SelloId = sello.SelloId.ToString("D", CultureInfo.InvariantCulture),
                Fecha = sello.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EventoDesde = sello.EventoDesde,
                EventoHasta = sello.EventoHasta,
                CantidadEventos = sello.CantidadEventos,
                HashRaiz = sello.HashRaiz,
                ComprobanteArchivoId = sello.ComprobanteArchivoId.ToString("D", CultureInfo.InvariantCulture),
                ComprobanteNombre = sello.ComprobanteNombre,
                ComprobanteHuellaSha256 = sello.ComprobanteHuellaSha256,
                ComprobanteTamanoBytes = sello.ComprobanteTamanoBytes,
                EmitidoEnUtc = sello.EmitidoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            },
        };
    }

    /// <inheritdoc />
    public override async Task<ConsultarSellosBitacoraRespuesta> ConsultarSellosBitacora(
        ConsultarSellosBitacoraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearFechaOpcional(request.Fecha, out var fecha))
        {
            return new ConsultarSellosBitacoraRespuesta
            {
                Exito = false,
                Error = CrearError("E-AUD-SELLO-FECHA", "La fecha del sello debe usar el formato AAAA-MM-DD.", TipoError.Funcional),
            };
        }

        var respuesta = await servicio.ConsultarSellos(fecha, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new ConsultarSellosBitacoraRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.Error.Codigo,
                    respuesta.Error.Mensaje,
                    respuesta.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional),
            };
        }

        var salida = new ConsultarSellosBitacoraRespuesta { Exito = true };
        foreach (var item in respuesta.Datos!)
        {
            var eventoHasta = item.EventoHasta ?? item.EventoDesde;
            var cantidad = eventoHasta >= item.EventoDesde
                ? (int)Math.Min(int.MaxValue, eventoHasta - item.EventoDesde + 1)
                : 0;

            salida.Sellos.Add(new SelloBitacoraDatos
            {
                SelloId = item.SelloId.ToString("D", CultureInfo.InvariantCulture),
                Fecha = item.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EventoDesde = item.EventoDesde,
                EventoHasta = eventoHasta,
                CantidadEventos = cantidad,
                HashRaiz = item.HashRaiz,
                ComprobanteArchivoId = item.ComprobanteArchivoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                ComprobanteNombre = item.ComprobanteNombre ?? string.Empty,
                ComprobanteHuellaSha256 = item.ComprobanteHuellaSha256 ?? string.Empty,
                ComprobanteTamanoBytes = item.ComprobanteTamanoBytes ?? 0L,
                EmitidoEnUtc = item.EmitidoEnUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            });
        }

        return salida;
    }

    private static bool IntentarParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        fecha = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var valor))
        {
            return false;
        }

        fecha = valor;
        return true;
    }

    private static bool IntentarParsearGuidOpcional(string? texto, out Guid? id)
    {
        id = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        if (!Guid.TryParseExact(texto.Trim(), "D", out var valor) || valor == Guid.Empty)
        {
            return false;
        }

        id = valor;
        return true;
    }

    private static SellarBitacoraRespuesta RechazarSello(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, tipo),
        };

    private static Error CrearError(string codigo, string mensaje, TipoError tipo) =>
        new() { Codigo = codigo, Mensaje = mensaje, Tipo = tipo };
}
