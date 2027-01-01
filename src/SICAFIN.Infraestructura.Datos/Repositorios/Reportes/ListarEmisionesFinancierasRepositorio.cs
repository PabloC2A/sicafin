using Dapper;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Reportes;

/// <summary>Proyección de las emisiones históricas, sin documentos ni datos de personas.</summary>
public sealed class ListarEmisionesFinancierasRepositorio(FabricaConexiones fabrica) : IListarEmisionesFinancierasRepositorio
{
    private const string Origen = """
        FROM rep_reporte_emitido r
        JOIN con_periodo_contable p ON p.periodo_contable_id = r.periodo_contable_id
        JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
        WHERE r.tipo = 'ESTADO_FINANCIERO'
          AND (@periodo = '' OR (e.anio = @anio AND p.mes = @mes))
          AND (@version IS NULL OR r.version = @version)

        """;
    private const string SqlConteo = """
        SELECT count(*) AS TotalRegistros,
               count(CASE WHEN r.estado = 'FIRMADO' THEN 1 END) AS TotalFirmados,
               count(CASE WHEN r.version > 1 THEN 1 END) AS TotalReemplazos

        """ + Origen;
    private const string SqlPagina = """
        SELECT r.reporte_emitido_id AS ReporteEmitidoId,
               CAST(printf('%04d-%02d', e.anio, p.mes) AS TEXT) AS Periodo,
               r.fecha_corte AS FechaCorte, r.tipo_estado AS TipoEstado, r.version AS Version,
               r.estado AS Estado, r.registros AS CantidadLineas

        """ + Origen + """
        ORDER BY e.anio DESC, p.mes DESC, r.fecha_corte DESC, r.tipo_estado, r.version DESC, r.reporte_emitido_id
        LIMIT @limite OFFSET @salto;
        """;

    public async Task<PaginaEmisionesFinancieras> ListarAsync(
        FiltroEmisionesFinancieras filtro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var periodo = filtro.Periodo;
        var parametros = new
        {
            periodo,
            anio = periodo.Length == 7 ? int.Parse(periodo.AsSpan(0, 4), System.Globalization.CultureInfo.InvariantCulture) : 0,
            mes = periodo.Length == 7 ? int.Parse(periodo.AsSpan(5, 2), System.Globalization.CultureInfo.InvariantCulture) : 0,
            version = filtro.Version,
            limite = filtro.TamanoPagina,
            salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina,
        };

        cancellationToken.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var transaccion = conexion.BeginTransaction(deferred: true);
        var conteo = await conexion.QuerySingleAsync<ConteoEmisionesDb>(
            new CommandDefinition(SqlConteo, parametros, transaccion, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (conteo.TotalRegistros == 0 || parametros.salto >= conteo.TotalRegistros)
        {
            return new PaginaEmisionesFinancieras(filtro.Pagina, conteo.TotalRegistros,
                conteo.TotalFirmados, conteo.TotalReemplazos, []);
        }

        var filas = await conexion.QueryAsync<EmisionFinancieraDb>(
            new CommandDefinition(SqlPagina, parametros, transaccion, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return new PaginaEmisionesFinancieras(filtro.Pagina, conteo.TotalRegistros, conteo.TotalFirmados,
            conteo.TotalReemplazos, [.. filas.Select(static f => f.AModelo())]);
    }

    private sealed class ConteoEmisionesDb
    {
        public long TotalRegistros { get; init; }
        public long TotalFirmados { get; init; }
        public long TotalReemplazos { get; init; }
    }

    private sealed class EmisionFinancieraDb
    {
        public string ReporteEmitidoId { get; init; } = string.Empty;
        public string Periodo { get; init; } = string.Empty;
        public string FechaCorte { get; init; } = string.Empty;
        public string TipoEstado { get; init; } = string.Empty;
        public int Version { get; init; }
        public string Estado { get; init; } = string.Empty;
        public int CantidadLineas { get; init; }

        public FilaEmisionFinanciera AModelo() => new(
            ReporteEmitidoId, Periodo, FechaCorte, TipoEstado, Version, Estado, CantidadLineas);
    }
}
