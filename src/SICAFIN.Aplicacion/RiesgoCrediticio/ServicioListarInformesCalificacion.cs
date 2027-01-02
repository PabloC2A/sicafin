using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.RiesgoCrediticio;

/// <summary>Autoriza la consulta paginada con el mismo permiso que la consulta individual.</summary>
public sealed class ServicioListarInformesCalificacion(
    EjecutorConsultaAutorizada ejecutor,
    IListarInformesCalificacionRepositorio repositorio)
{
    private static readonly PoliticaAutorizacion s_lectura = PoliticaAutorizacion.PermisoEfectivo(
        ServicioElaborarInformeDeCalificacion.PermisoElaborarInforme,
        "No tiene permiso para consultar informes de calificación.");

    public Task<RespuestaAplicacion<PaginaInformesCalificacion>> ListarAsync(
        FiltroInformesCalificacion filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return ejecutor.EjecutarParaServicioAsync<PaginaInformesCalificacion>(
            s_lectura,
            async (_, token) =>
            {
                var consulta = filtro with
                {
                    Busqueda = filtro.Busqueda.Trim(),
                    Estado = filtro.Estado.Trim().ToUpperInvariant(),
                    Pagina = Math.Max(1, filtro.Pagina),
                    TamanoPagina = filtro.TamanoPagina == 0 ? 8 : filtro.TamanoPagina,
                };
                if (consulta.Busqueda.Length > 200 || filtro.Pagina is < 0 or > 100_000
                    || consulta.TamanoPagina is < 1 or > 8
                    || consulta.Estado is not ("" or "BORRADOR" or "APROBADO" or "PRESENTADO"))
                {
                    return Error.Funcional("E-CRE-INFORME-LISTADO-FILTRO", "Revise los filtros y la página solicitada.");
                }

                return await repositorio.ListarAsync(consulta, token).ConfigureAwait(false);
            }, ct);
    }
}
