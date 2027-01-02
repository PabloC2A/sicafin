using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.AuditoriaInterna;

public sealed class ServicioListarAuditoria(EjecutorConsultaAutorizada ejecutor, IListarAuditoriaRepositorio repositorio)
{
    public Task<RespuestaAplicacion<PaginaListadoAuditoria>> ListarAsync(
        RecursoListadoAuditoria recurso, FiltroListadoAuditoria filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(filtro);
        string permiso = recurso switch
        {
            RecursoListadoAuditoria.Auditorias => ServicioPlanificarYEjecutarAuditoria.PermisoPlanificarYEjecutarAuditoria,
            RecursoListadoAuditoria.Planes => ServicioSeguirPlanDeAccion.PermisoSeguirPlanDeAccion,
            RecursoListadoAuditoria.Revisiones => ServicioRevisarCartera.PermisoRevisarCartera,
            _ => throw new ArgumentOutOfRangeException(nameof(recurso)),
        };
        var politica = PoliticaAutorizacion.PermisoEfectivo(permiso,
            "No tiene permiso para consultar este listado de auditoría.", excluirAuditor: false);

        return ejecutor.EjecutarParaServicioAsync<PaginaListadoAuditoria>(
            acceso =>
            {
                var autorizado = politica.Evaluar(acceso);
                return autorizado.EsFallo ? autorizado : Auditor.ValidarIndependencia(acceso.Roles);
            },
            async (_, token) =>
            {
                var consulta = filtro with
                {
                    Busqueda = filtro.Busqueda.Trim(),
                    Filtro = filtro.Filtro.Trim().ToUpperInvariant(),
                    Pagina = Math.Max(1, filtro.Pagina),
                    TamanoPagina = filtro.TamanoPagina == 0 ? 8 : filtro.TamanoPagina,
                };
                bool filtroValido = consulta.Filtro.Length == 0 || recurso switch
                {
                    RecursoListadoAuditoria.Auditorias => consulta.Filtro is "INTERNA" or "EXTERNA_ANUAL" or "ARQUEO" or "REVISION_CARTERA" or "INSPECCION_SEPS",
                    RecursoListadoAuditoria.Planes => consulta.Filtro is "PENDIENTE" or "EN_CURSO" or "CUMPLIDO",
                    RecursoListadoAuditoria.Revisiones => consulta.Filtro is "MENSUAL" or "TRIMESTRAL",
                    _ => false,
                };
                if (!filtroValido || consulta.Busqueda.Length > 200 || filtro.Pagina is < 0 or > 100_000
                    || consulta.TamanoPagina is < 1 or > 8)
                {
                    return Error.Funcional("E-AUD-LISTADO-FILTRO", "Revise los filtros y la página solicitada.");
                }
                return await repositorio.ListarAsync(recurso, consulta, token).ConfigureAwait(false);
            }, ct);
    }
}
