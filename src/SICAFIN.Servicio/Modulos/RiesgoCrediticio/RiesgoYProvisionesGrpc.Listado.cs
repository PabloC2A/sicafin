using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.RiesgoCrediticio;

namespace SICAFIN.Servicio.Modulos.RiesgoCrediticio;

public sealed partial class RiesgoYProvisionesGrpc
{
    public override async Task<ListarInformesCalificacionRespuesta> ListarInformesCalificacion(
        ListarInformesCalificacionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (listadoInformes is null)
        {
            return new() { Error = CrearError("E-CRE-INFORME-LISTADO", "La consulta de informes no está disponible.", true) };
        }

        var resultado = await listadoInformes.ListarAsync(new FiltroInformesCalificacion(
            request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina),
            context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo || resultado.Datos is not { } pagina)
        {
            return new()
            {
                Error = CrearError(resultado.Error?.Codigo ?? "E-CRE-INFORME-LISTADO",
                    resultado.Error?.Mensaje ?? "No se pudieron consultar los informes de calificación.",
                    resultado.Error?.EsTecnico ?? true),
            };
        }

        var respuesta = new ListarInformesCalificacionRespuesta
        {
            Exito = true,
            TotalRegistros = pagina.TotalRegistros,
            Pagina = pagina.Pagina,
        };
        respuesta.Filas.AddRange(pagina.Filas.Select(static f => new InformeCalificacionResumen
        {
            InformeCalificacionId = f.InformeCalificacionId,
            FechaCorte = f.FechaCorte,
            Estado = f.Estado,
            FechaPresentacion = f.FechaPresentacion,
        }));
        return respuesta;
    }
}
