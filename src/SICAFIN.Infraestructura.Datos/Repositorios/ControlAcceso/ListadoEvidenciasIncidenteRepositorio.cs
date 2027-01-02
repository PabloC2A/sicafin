using Dapper;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

public sealed class ListadoEvidenciasIncidenteRepositorio(FabricaConexiones fabrica) : IListarEvidenciasIncidenteRepositorio
{
    private const string Origen = """
        FROM cmp_archivo_digital
        WHERE registrado_por = @actor AND tipo_documental = 'EVIDENCIA'
          AND clasificacion IN ('PUBLICA', 'INTERNA', 'CONFIDENCIAL')
          AND (@busqueda = '' OR instr(lower('Ref. ' || substr(archivo_id, -8)), @busqueda) > 0
            OR instr(lower(registrado_en), @busqueda) > 0)
        """;

    public async Task<PaginaEvidenciasIncidente> ListarAsync(Guid actor, FiltroEvidenciasIncidente filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(filtro);
        ArgumentOutOfRangeException.ThrowIfLessThan(filtro.TamanoPagina, 1);
        var pagina = Math.Max(1, filtro.Pagina);
        var parametros = new
        {
            actor = actor.ToString("D"),
            busqueda = filtro.Busqueda.ToLowerInvariant(),
            limite = filtro.TamanoPagina,
            salto = (long)(pagina - 1) * filtro.TamanoPagina,
        };
        ct.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var tx = conexion.BeginTransaction(deferred: true);
        var total = await conexion.QuerySingleAsync<long>(new CommandDefinition("SELECT count(*) " + Origen,
            parametros, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (total == 0)
        {
            return new(1, 0, []);
        }

        if (parametros.salto >= total)
        {
            pagina = (int)Math.Max(1L, ((total - 1) / filtro.TamanoPagina) + 1);
            parametros = parametros with { salto = (long)(pagina - 1) * filtro.TamanoPagina };
        }

        var filas = await conexion.QueryAsync<FilaDb>(new CommandDefinition("""
            SELECT archivo_id AS ArchivoId, CAST('Ref. ' || upper(substr(archivo_id, -8)) AS TEXT) AS Referencia,
                   registrado_en AS RegistradoEn
            """ + " " + Origen + " ORDER BY registrado_en DESC, archivo_id LIMIT @limite OFFSET @salto",
            parametros, tx, cancellationToken: ct)).ConfigureAwait(false);
        return new(pagina, total, [.. filas.Select(f => new FilaEvidenciaIncidente(f.ArchivoId, f.Referencia, f.RegistradoEn))]);
    }

    private sealed class FilaDb
    {
        public string ArchivoId { get; init; } = string.Empty;
        public string Referencia { get; init; } = string.Empty;
        public string RegistradoEn { get; init; } = string.Empty;
    }
}
