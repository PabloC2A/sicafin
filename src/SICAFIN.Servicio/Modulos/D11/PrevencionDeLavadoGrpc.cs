using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D11;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D11;

/// <summary>gRPC adapter of D11: translates the transport message and delegates to the application.</summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class PrevencionDeLavadoGrpc(ServicioMantenerListasFactoresYSenalesDeAlerta mantenimiento)
    : ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoBase
{
    public override async Task<MantenerElementoDeLavadoRespuesta> MantenerElementoDeLavado(
        MantenerElementoDeLavadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        // An unreadable id travels as Guid.Empty and a missing element as null; the application rejects both.
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        var respuesta = await mantenimiento.MantenerParaServicio(
            new MantenerElementoDeLavadoComando(comandoId, Traducir(request)),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.EsFallo
            ? new MantenerElementoDeLavadoRespuesta
            {
                Error = new Error
                {
                    Codigo = respuesta.Error.Codigo,
                    Mensaje = respuesta.Error.Mensaje,
                    Tipo = respuesta.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional,
                },
            }
            : new MantenerElementoDeLavadoRespuesta
            {
                Exito = true,
                ElementoId = respuesta.Datos!.ElementoId.ToString("D"),
            };
    }

    private static ElementoDeLavado? Traducir(MantenerElementoDeLavadoSolicitud solicitud) => solicitud.ElementoCase switch
    {
        MantenerElementoDeLavadoSolicitud.ElementoOneofCase.ListaControl => new ListaControlEntrada(
            solicitud.ListaControl.Fuente,
            ParsearFecha(solicitud.ListaControl.FechaVersion)),
        MantenerElementoDeLavadoSolicitud.ElementoOneofCase.FactorRiesgo => new FactorRiesgoEntrada(
            TraducirDimension(solicitud.FactorRiesgo.Dimension),
            solicitud.FactorRiesgo.Descripcion,
            solicitud.FactorRiesgo.Peso?.Millonesimas ?? 0,
            solicitud.FactorRiesgo.MetodologiaVersion),
        MantenerElementoDeLavadoSolicitud.ElementoOneofCase.SenalAlerta => new SenalAlertaEntrada(
            solicitud.SenalAlerta.Codigo,
            solicitud.SenalAlerta.Descripcion,
            solicitud.SenalAlerta.Tipologia),
        _ => null,
    };

    private static DateOnly ParsearFecha(string texto) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : default;

    private static string? TraducirDimension(DimensionFactorRiesgoContrato dimension) => dimension switch
    {
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoContraparte => "CONTRAPARTE",
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoProducto => "PRODUCTO",
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoCanal => "CANAL",
        DimensionFactorRiesgoContrato.DimensionFactorRiesgoGeografia => "GEOGRAFIA",
        _ => null,
    };
}
