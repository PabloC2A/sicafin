using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarEvidenciasIncidenteRespuesta> ListarEvidenciasIncidente(
        ListarEvidenciasIncidenteSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        const string noDisponible = "La consulta de evidencias no está disponible.";
        if (servicioListadoEvidencias is null)
        {
            return new() { Error = new Error { Codigo = "E-SEG-EVIDENCIAS", Mensaje = noDisponible, Tipo = TipoError.Tecnico } };
        }
        var resultado = await servicioListadoEvidencias.ListarAsync(
            new(request.Busqueda, request.Pagina, request.TamanoPagina), context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo || resultado.Datos is not { } pagina)
        {
            return new()
            {
                Error = new Error
                {
                    Codigo = resultado.Error?.Codigo ?? "E-SEG-EVIDENCIAS",
                    Mensaje = resultado.Error?.Mensaje ?? noDisponible,
                    Tipo = resultado.Error is { EsTecnico: false } ? TipoError.Funcional : TipoError.Tecnico,
                },
            };
        }
        var respuesta = new ListarEvidenciasIncidenteRespuesta
        {
            Exito = true,
            Pagina = pagina.Pagina,
            TotalRegistros = pagina.TotalRegistros,
        };
        respuesta.Filas.AddRange(pagina.Filas.Select(f => new EvidenciaIncidenteResumen
        {
            ArchivoId = f.ArchivoId,
            Referencia = f.Referencia,
            RegistradoEn = f.RegistradoEn,
        }));
        return respuesta;
    }
}
