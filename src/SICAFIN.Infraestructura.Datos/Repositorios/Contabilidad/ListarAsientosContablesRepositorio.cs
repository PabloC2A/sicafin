using Dapper;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;

/// <summary>Proyección SQLite de los comprobantes para el registro y la revisión contable.</summary>
public sealed class ListarAsientosContablesRepositorio(FabricaConexiones fabrica) : IListarAsientosContablesRepositorio
{
    private const string GlosaConsultable = """
        CAST(CASE WHEN a.glosa GLOB '*[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]*'
                  THEN 'Glosa protegida' ELSE a.glosa END AS TEXT)
        """;

    private const string OrigenConsulta = """
        FROM con_asiento_contable a
        JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
        JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
        WHERE (@periodo = '' OR (e.anio = @anio AND p.mes = @mes))
          AND (@estado = '' OR a.estado = @estado)
          AND (@fechaDesde = '' OR a.fecha >= @fechaDesde)
          AND (@fechaHasta = '' OR a.fecha <= @fechaHasta)
          AND (@busqueda = ''
               OR instr(lower(a.numero), @busqueda) > 0
               OR instr(lower(replace(replace(replace(replace(replace(replace(replace(
        """ + GlosaConsultable + """
                    , 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), @busqueda) > 0)

        """;
    private const string SqlConteo = "SELECT count(*) " + OrigenConsulta;
    private const string SqlPagina = """
        SELECT a.asiento_id AS AsientoId, a.numero AS Numero, a.fecha AS Fecha,
               CAST(printf('%04d-%02d', e.anio, p.mes) AS TEXT) AS Periodo,
               a.tipo AS Tipo, a.estado AS Estado,
        """ + GlosaConsultable + """
               AS Glosa, a.origen AS Origen,
               a.total_debe AS TotalDebeCentavos, a.total_haber AS TotalHaberCentavos,
               (a.estado = 'BORRADOR' AND a.origen = 'MANUAL' AND a.revierte_asiento_id IS NULL
                    AND a.total_debe > 0 AND a.total_debe = a.total_haber) AS PuedeAprobar,
               (a.estado = 'BORRADOR' AND a.origen = 'MANUAL' AND a.revierte_asiento_id IS NULL) AS PuedeRechazar,
               (a.estado = 'BORRADOR' OR (
                    a.estado = 'APROBADO'
                    AND (a.origen = 'MANUAL' OR NOT EXISTS(SELECT 1 FROM tes_transaccion t WHERE t.asiento_id = a.asiento_id))
                    AND NOT EXISTS(SELECT 1 FROM con_asiento_contable r
                                   WHERE r.revierte_asiento_id = a.asiento_id AND r.estado <> 'ANULADO')
               )) AS PuedeRevertir,
               (a.estado = 'BORRADOR' AND a.revierte_asiento_id IS NOT NULL) AS PuedeAprobarReverso

        """ + OrigenConsulta + """
        ORDER BY a.fecha DESC, a.numero DESC, a.asiento_id
        LIMIT @limite OFFSET @salto;
        """;

    /// <inheritdoc />
    public async Task<PaginaAsientosContables> ListarAsync(FiltroAsientosContables filtro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var periodo = filtro.Periodo;
        var parametros = new
        {
            periodo,
            anio = periodo.Length == 7 ? int.Parse(periodo.AsSpan(0, 4), System.Globalization.CultureInfo.InvariantCulture) : 0,
            mes = periodo.Length == 7 ? int.Parse(periodo.AsSpan(5, 2), System.Globalization.CultureInfo.InvariantCulture) : 0,
            estado = filtro.Estado,
            fechaDesde = filtro.FechaDesde,
            fechaHasta = filtro.FechaHasta,
            busqueda = NormalizacionBusquedaSqlite.Normalizar(filtro.Busqueda),
            limite = filtro.TamanoPagina,
            salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina,
        };

        cancellationToken.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var transaccion = conexion.BeginTransaction(deferred: true);
        var total = await conexion.QuerySingleAsync<long>(
            new CommandDefinition(SqlConteo, parametros, transaccion, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (total == 0 || parametros.salto >= total)
        {
            return new PaginaAsientosContables(filtro.Pagina, total, []);
        }

        var filas = await conexion.QueryAsync<FilaAsientoDb>(
            new CommandDefinition(SqlPagina, parametros, transaccion, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return new PaginaAsientosContables(filtro.Pagina, total, [.. filas.Select(static fila => fila.AModelo())]);
    }

    private sealed class FilaAsientoDb
    {
        public string AsientoId { get; init; } = string.Empty;
        public string Numero { get; init; } = string.Empty;
        public string Fecha { get; init; } = string.Empty;
        public string Periodo { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string Glosa { get; init; } = string.Empty;
        public string Origen { get; init; } = string.Empty;
        public long TotalDebeCentavos { get; init; }
        public long TotalHaberCentavos { get; init; }
        public bool PuedeAprobar { get; init; }
        public bool PuedeRechazar { get; init; }
        public bool PuedeRevertir { get; init; }
        public bool PuedeAprobarReverso { get; init; }

        public FilaListadoAsientoContable AModelo() => new(
            AsientoId, Numero, Fecha, Periodo, Tipo, Estado, Glosa, Origen, TotalDebeCentavos, TotalHaberCentavos,
            PuedeAprobar, PuedeRechazar, PuedeRevertir, PuedeAprobarReverso);
    }
}
