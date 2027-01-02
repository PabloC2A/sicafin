using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Reportes;

/// <summary>Consulta el historial de emisiones con el permiso funcional del módulo.</summary>
public sealed class ServicioListarEmisionesFinancieras(
    EjecutorConsultaAutorizada ejecutor, IListarEmisionesFinancierasRepositorio repositorio)
{
    private const int TamanoPagina = 8;
    private static readonly PoliticaAutorizacion s_lectura = PoliticaAutorizacion.PermisoEfectivo(
        ServicioEmitirEstadosFinancieros.PermisoEmitirEstadosFinancieros,
        "No tiene permiso para consultar emisiones financieras.");

    public Task<RespuestaAplicacion<PaginaEmisionesFinancieras>> ListarAsync(
        FiltroEmisionesFinancieras filtro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return ejecutor.EjecutarParaServicioAsync<PaginaEmisionesFinancieras>(
            s_lectura,
            async (_, token) =>
            {
                var consulta = filtro with
                {
                    Periodo = filtro.Periodo.Trim(),
                    Pagina = Math.Max(1, filtro.Pagina),
                    TamanoPagina = filtro.TamanoPagina == 0 ? TamanoPagina : filtro.TamanoPagina,
                };
                if (filtro.Pagina is < 0 or > 100_000 || consulta.TamanoPagina is < 1 or > TamanoPagina
                    || consulta.Version is < 1
                    || (consulta.Periodo.Length != 0 && !DateOnly.TryParseExact(consulta.Periodo + "-01",
                        "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly _)))
                {
                    return Error.Funcional("E-REP-LISTADO-FILTRO", "Revise el período, la versión y la página solicitada.");
                }

                return await repositorio.ListarAsync(consulta, token).ConfigureAwait(false);
            },
            cancellationToken);
    }
}
