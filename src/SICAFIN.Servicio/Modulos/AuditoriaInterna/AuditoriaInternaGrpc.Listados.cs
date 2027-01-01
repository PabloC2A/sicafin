using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Contratos.AuditoriaInterna;

namespace SICAFIN.Servicio.Modulos.AuditoriaInterna;

public sealed partial class AuditoriaInternaGrpc
{
    public override Task<ListadoAuditoriaRespuesta> ListarAuditorias(ListadoAuditoriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoAuditoria.Auditorias, request, context.CancellationToken);

    public override Task<ListadoAuditoriaRespuesta> ListarPlanesAccion(ListadoAuditoriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoAuditoria.Planes, request, context.CancellationToken);

    public override Task<ListadoAuditoriaRespuesta> ListarRevisionesCartera(ListadoAuditoriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoAuditoria.Revisiones, request, context.CancellationToken);

    private async Task<ListadoAuditoriaRespuesta> ListarAsync(RecursoListadoAuditoria recurso, ListadoAuditoriaSolicitud request, CancellationToken ct)
    {
        const string noDisponible = "El listado de auditoría no está disponible.";
        if (servicioListado is null)
        {
            return new() { Error = CrearError("E-AUD-LISTADO", noDisponible, true) };
        }
        var resultado = await servicioListado.ListarAsync(recurso,
            new(request.Busqueda, request.Filtro, request.Pagina, request.TamanoPagina), ct).ConfigureAwait(false);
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
