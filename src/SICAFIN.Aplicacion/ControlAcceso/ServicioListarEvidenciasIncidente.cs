using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.ControlAcceso;

public sealed class ServicioListarEvidenciasIncidente(EjecutorConsultaAutorizada ejecutor, IListarEvidenciasIncidenteRepositorio repositorio)
{
    private static readonly PoliticaAutorizacion Permiso = PoliticaAutorizacion.PermisoEfectivo(
        ServicioGestionarIncidenteDeSeguridad.PermisoGestionarIncidenteDeSeguridad,
        "No tiene permiso para seleccionar evidencias de incidentes.");

    public Task<RespuestaAplicacion<PaginaEvidenciasIncidente>> ListarAsync(FiltroEvidenciasIncidente filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(filtro);
        return ejecutor.EjecutarParaServicioAsync<PaginaEvidenciasIncidente>(Permiso, async (actor, token) =>
        {
            var consulta = filtro with
            {
                Busqueda = filtro.Busqueda.Trim(),
                Pagina = Math.Max(1, filtro.Pagina),
                TamanoPagina = filtro.TamanoPagina == 0 ? 8 : filtro.TamanoPagina,
            };
            if (consulta.Busqueda.Length > 200 || filtro.Pagina is < 0 or > 100_000 || consulta.TamanoPagina is < 1 or > 8)
            {
                return Error.Funcional("E-SEG-EVIDENCIAS-FILTRO", "Revise la búsqueda y la página solicitada.");
            }
            return await repositorio.ListarAsync(actor, consulta, token).ConfigureAwait(false);
        }, ct);
    }
}
