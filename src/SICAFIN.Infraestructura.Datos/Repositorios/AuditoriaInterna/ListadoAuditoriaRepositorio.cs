using Dapper;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;

public sealed class ListadoAuditoriaRepositorio(FabricaConexiones fabrica) : IListarAuditoriaRepositorio
{
    private const string Auditorias = """
        SELECT auditoria_id AS Id, CAST('Ref. ' || upper(substr(auditoria_id, -8)) AS TEXT) AS Referencia,
               tipo AS Tipo, periodo_desde AS Fecha, CAST(coalesce(periodo_hasta, '') AS TEXT) AS FechaHasta,
               CAST(CASE WHEN opinion IS NULL THEN 'PENDIENTE' ELSE 'EMITIDO' END AS TEXT) AS Estado,
               CAST('' AS TEXT) AS Descripcion, tipo AS Filtro
        FROM aud_auditoria
        """;
    private const string Planes = """
        SELECT p.plan_accion_id AS Id, CAST('Ref. ' || upper(substr(p.plan_accion_id, -8)) AS TEXT) AS Referencia,
               h.riesgo AS Tipo, CAST(coalesce(p.fecha_compromiso, '') AS TEXT) AS Fecha,
               CAST('' AS TEXT) AS FechaHasta, p.estado AS Estado,
               CAST(CASE WHEN p.accion GLOB '*[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]*'
                         THEN 'Acción con datos reservados' ELSE p.accion END AS TEXT) AS Descripcion, p.estado AS Filtro
        FROM aud_plan_accion p
        JOIN aud_hallazgo h ON h.hallazgo_id = p.hallazgo_id
        """;
    private const string Revisiones = """
        SELECT revision_cartera_id AS Id, CAST('Ref. ' || upper(substr(revision_cartera_id, -8)) AS TEXT) AS Referencia,
               periodicidad AS Tipo, fecha_corte AS Fecha, CAST('' AS TEXT) AS FechaHasta,
               CAST('REGISTRADA' AS TEXT) AS Estado, CAST('' AS TEXT) AS Descripcion, periodicidad AS Filtro
        FROM cre_revision_cartera
        """;

    public async Task<PaginaListadoAuditoria> ListarAsync(
        RecursoListadoAuditoria recurso, FiltroListadoAuditoria filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(filtro);
        ArgumentOutOfRangeException.ThrowIfLessThan(filtro.TamanoPagina, 1);
        string origen = recurso switch
        {
            RecursoListadoAuditoria.Auditorias => Auditorias,
            RecursoListadoAuditoria.Planes => Planes,
            RecursoListadoAuditoria.Revisiones => Revisiones,
            _ => throw new ArgumentOutOfRangeException(nameof(recurso)),
        };
        string filtrado = $"""
            FROM ({origen})
            WHERE (@filtro = '' OR Filtro = @filtro)
              AND (@busqueda = '' OR instr(lower(Referencia), @busqueda) > 0
                OR instr(lower(Tipo), @busqueda) > 0 OR instr(Fecha, @busqueda) > 0
                OR instr(FechaHasta, @busqueda) > 0
                OR instr(lower(replace(replace(replace(replace(replace(replace(replace(Descripcion,
                    'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), @busqueda) > 0)
            """;
        var pagina = Math.Max(1, filtro.Pagina);
        var parametros = new
        {
            busqueda = NormalizacionBusquedaSqlite.Normalizar(filtro.Busqueda),
            filtro = filtro.Filtro,
            limite = filtro.TamanoPagina,
            salto = (long)(pagina - 1) * filtro.TamanoPagina,
        };
        ct.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var tx = conexion.BeginTransaction(deferred: true);
        long total = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) " + filtrado, parametros, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (total == 0)
        {
            return new(1, 0, []);
        }

        if (parametros.salto >= total)
        {
            pagina = (int)Math.Max(1L, ((total - 1) / filtro.TamanoPagina) + 1);
            parametros = parametros with { salto = (long)(pagina - 1) * filtro.TamanoPagina };
        }

        var filas = await conexion.QueryAsync<FilaDb>(new CommandDefinition(
            $"SELECT Id, Referencia, Tipo, Fecha, FechaHasta, Estado, Descripcion {filtrado} ORDER BY Fecha DESC, Id LIMIT @limite OFFSET @salto",
            parametros, tx, cancellationToken: ct)).ConfigureAwait(false);
        return new(pagina, total, [.. filas.Select(f => f.Modelo())]);
    }

    private sealed class FilaDb
    {
        public string Id { get; init; } = string.Empty;
        public string Referencia { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public string Fecha { get; init; } = string.Empty;
        public string FechaHasta { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public FilaListadoAuditoria Modelo() => new(Id, Referencia, Tipo, Fecha, FechaHasta, Estado, Descripcion);
    }
}
