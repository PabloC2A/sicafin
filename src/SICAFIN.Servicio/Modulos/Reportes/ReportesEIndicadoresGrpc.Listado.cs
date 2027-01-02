using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;

namespace SICAFIN.Servicio.Modulos.Reportes;

public sealed partial class ReportesEIndicadoresGrpc
{
    public override async Task<ListarEmisionesFinancierasRespuesta> ListarEmisionesFinancieras(
        ListarEmisionesFinancierasSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (listadoEmisiones is null)
        {
            return new ListarEmisionesFinancierasRespuesta
            {
                Error = CrearError("E-REP-LISTADO-NO-DISPONIBLE", "La consulta de emisiones no está disponible.", TipoError.Tecnico),
            };
        }

        var filtro = new FiltroEmisionesFinancieras(request.Periodo, request.HasVersion ? request.Version : null,
            request.Pagina, request.TamanoPagina);
        var resultado = await listadoEmisiones.ListarAsync(filtro, context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo || resultado.Datos is not { } pagina)
        {
            return new ListarEmisionesFinancierasRespuesta
            {
                Error = resultado.Error is { } error ? MapearError(error)
                    : CrearError("E-REP-LISTADO-NO-DISPONIBLE", "La consulta de emisiones no está disponible.", TipoError.Tecnico),
            };
        }

        var respuesta = new ListarEmisionesFinancierasRespuesta
        {
            Exito = true,
            Pagina = pagina.Pagina,
            TotalRegistros = pagina.TotalRegistros,
            TotalFirmados = pagina.TotalFirmados,
            TotalReemplazos = pagina.TotalReemplazos,
        };
        respuesta.Filas.AddRange(pagina.Filas.Select(static f => new EmisionFinancieraResumen
        {
            ReporteEmitidoId = f.ReporteEmitidoId,
            Periodo = f.Periodo,
            FechaCorte = f.FechaCorte,
            TipoEstado = f.TipoEstado,
            Version = f.Version,
            Estado = f.Estado,
            CantidadLineas = f.CantidadLineas,
        }));
        return respuesta;
    }
}
