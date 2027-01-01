using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Contabilidad;

/// <summary>Autoriza y ejecuta la consulta paginada para registro y revisión contable.</summary>
public sealed class ServicioListarAsientosContables(
    EjecutorConsultaAutorizada ejecutor,
    IListarAsientosContablesRepositorio repositorio)
{
    private const int TamanoPagina = 8;
    private const int PaginaMaxima = 100_000;
    private const string MensajeDenegado = "No tiene permiso para consultar asientos contables.";

    private static readonly PoliticaAutorizacion s_lectura = PoliticaAutorizacion.AlgunoDe(
        MensajeDenegado, [], [
            ServicioRegistrarAsientoManual.PermisoRegistrarAsientoManual,
            ServicioCorregirAsiento.PermisoCorregirAsiento,
        ]);
    private static readonly PoliticaAutorizacion s_revision = PoliticaAutorizacion.PermisoEfectivo(
        ServicioRegistrarAsientoManual.PermisoRegistrarAsientoManual, MensajeDenegado);
    private static readonly PoliticaAutorizacion s_correccion = PoliticaAutorizacion.PermisoEfectivo(
        ServicioCorregirAsiento.PermisoCorregirAsiento, MensajeDenegado);

    /// <summary>Devuelve el resultado de la consulta y limita las acciones a los permisos efectivos.</summary>
    public Task<RespuestaAplicacion<PaginaAsientosContables>> ListarAsync(
        FiltroAsientosContables filtro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var puedeRevisar = false;
        var puedeCorregir = false;
        return ejecutor.EjecutarParaServicioAsync<PaginaAsientosContables>(
            Evaluar,
            async (_, token) =>
            {
                var consulta = filtro with
                {
                    Busqueda = filtro.Busqueda.Trim(),
                    Periodo = filtro.Periodo.Trim(),
                    Estado = filtro.Estado.Trim().ToUpperInvariant(),
                    FechaDesde = filtro.FechaDesde.Trim(),
                    FechaHasta = filtro.FechaHasta.Trim(),
                    Pagina = Math.Max(1, filtro.Pagina),
                    TamanoPagina = filtro.TamanoPagina == 0 ? TamanoPagina : filtro.TamanoPagina,
                };
                if (consulta.Busqueda.Length > 200 || filtro.Pagina < 0 || filtro.Pagina > PaginaMaxima
                    || consulta.TamanoPagina is < 1 or > TamanoPagina
                    || consulta.Estado is not ("" or "BORRADOR" or "APROBADO" or "ANULADO")
                    || (consulta.Periodo.Length != 0 && !EsFecha(consulta.Periodo + "-01"))
                    || (consulta.FechaDesde.Length != 0 && !EsFecha(consulta.FechaDesde))
                    || (consulta.FechaHasta.Length != 0 && !EsFecha(consulta.FechaHasta))
                    || (consulta.FechaDesde.Length != 0 && consulta.FechaHasta.Length != 0
                        && string.CompareOrdinal(consulta.FechaDesde, consulta.FechaHasta) > 0))
                {
                    return Error.Funcional("E-CON-LISTADO-FILTRO", "Revise los filtros y la página solicitada.");
                }

                var pagina = await repositorio.ListarAsync(consulta, token).ConfigureAwait(false);
                return pagina with
                {
                    Filas = [.. pagina.Filas.Select(f => f with
                    {
                        PuedeAprobar = f.PuedeAprobar && puedeRevisar,
                        PuedeRechazar = f.PuedeRechazar && puedeRevisar,
                        PuedeRevertir = f.PuedeRevertir && puedeCorregir,
                        PuedeAprobarReverso = f.PuedeAprobarReverso && puedeCorregir,
                    })],
                };
            },
            cancellationToken);

        Resultado Evaluar(RolesYPermisosUsuario acceso)
        {
            puedeRevisar = s_revision.Evaluar(acceso).EsExito;
            puedeCorregir = s_correccion.Evaluar(acceso).EsExito;
            return s_lectura.Evaluar(acceso);
        }
    }

    private static bool EsFecha(string valor) =>
        DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
