using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Contratos.AuditoriaInterna;

namespace SICAFIN.Servicio.Modulos.AuditoriaInterna;

public sealed partial class AuditoriaInternaGrpc
{
    public override Task<ListadoAuditoriaRespuesta> ListarAuditorias(ListarAuditoriasSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoAuditoria.Auditorias, request.Busqueda, request.Filtro, request.Pagina, request.TamanoPagina, context.CancellationToken);
    }

    public override Task<ListadoAuditoriaRespuesta> ListarPlanesAccion(ListarPlanesAccionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoAuditoria.Planes, request.Busqueda, request.Filtro, request.Pagina, request.TamanoPagina, context.CancellationToken);
    }

    public override Task<ListadoAuditoriaRespuesta> ListarRevisionesCartera(ListarRevisionesCarteraSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoAuditoria.Revisiones, request.Busqueda, request.Filtro, request.Pagina, request.TamanoPagina, context.CancellationToken);
    }

    private async Task<ListadoAuditoriaRespuesta> ListarAsync(
        RecursoListadoAuditoria recurso, string busqueda, string filtro, int numeroPagina, int tamanoPagina, CancellationToken ct)
    {
        const string noDisponible = "El listado de auditoría no está disponible.";
        if (servicioListado is null)
        {
            return new() { Error = CrearError("E-AUD-LISTADO", noDisponible, true) };
        }
        var resultado = await servicioListado.ListarAsync(recurso,
            new(busqueda, filtro, numeroPagina, tamanoPagina), ct).ConfigureAwait(false);
        if (resultado.Datos is not { } pagina || resultado.EsFallo)
        {
            return new()
            {
                Error = CrearError(resultado.Error?.Codigo ?? "E-AUD-LISTADO",
                resultado.Error?.Mensaje ?? noDisponible, resultado.Error?.EsTecnico ?? true)
            };
        }
        var respuesta = new ListadoAuditoriaRespuesta
        {
            Exito = true,
            Pagina = pagina.Pagina,
            TotalRegistros = pagina.TotalRegistros,
        };
        respuesta.Filas.AddRange(pagina.Filas.Select(f => new RegistroAuditoriaResumen
        {
            Id = f.Id,
            Referencia = f.Referencia,
            Tipo = f.Tipo,
            Fecha = f.Fecha,
            FechaHasta = f.FechaHasta,
            Estado = f.Estado,
            Descripcion = f.Descripcion,
        }));
        return respuesta;
    }
}
