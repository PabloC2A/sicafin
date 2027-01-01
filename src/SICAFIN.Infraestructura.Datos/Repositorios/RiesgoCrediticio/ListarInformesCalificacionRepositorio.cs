using Dapper;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RiesgoCrediticio;

/// <summary>Listado de informes por fecha de corte y estado, sin datos personales.</summary>
public sealed class ListarInformesCalificacionRepositorio(FabricaConexiones fabrica)
    : IListarInformesCalificacionRepositorio
{
    private const string Origen = """
        FROM cre_informe_calificacion i
        WHERE (@estado = '' OR i.estado = @estado)
          AND (@busqueda = '' OR instr(i.fecha_corte, @busqueda) > 0 OR instr(strftime('%d/%m/%Y', i.fecha_corte), @busqueda) > 0)
        """;
    private const string SqlConteo = "SELECT count(*) " + Origen;
    private const string SqlPagina = """
        SELECT i.informe_calificacion_id AS InformeCalificacionId, i.fecha_corte AS FechaCorte,
               i.estado AS Estado, CAST(coalesce(i.fecha_presentacion, '') AS TEXT) AS FechaPresentacion

        """ + Origen + """

        ORDER BY i.fecha_corte DESC, i.informe_calificacion_id
        LIMIT @limite OFFSET @salto;
        """;

    public async Task<PaginaInformesCalificacion> ListarAsync(FiltroInformesCalificacion filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var parametros = new
        {
            busqueda = filtro.Busqueda,
            estado = filtro.Estado,
            limite = filtro.TamanoPagina,
            salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina,
        };
        ct.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var transaccion = conexion.BeginTransaction(deferred: true);
        var total = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            SqlConteo, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        if (total == 0 || parametros.salto >= total)
        {
            return new PaginaInformesCalificacion([], total, filtro.Pagina);
        }

        var filas = await conexion.QueryAsync<FilaDb>(new CommandDefinition(
            SqlPagina, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return new PaginaInformesCalificacion([.. filas.Select(static f => new FilaInformeCalificacion(
            f.InformeCalificacionId, f.FechaCorte, f.Estado, f.FechaPresentacion))], total, filtro.Pagina);
    }

    private sealed class FilaDb
    {
        public string InformeCalificacionId { get; init; } = string.Empty;
        public string FechaCorte { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string FechaPresentacion { get; init; } = string.Empty;
    }
}
