using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;

/// <summary>
/// Repositorio Dapper de solo lectura para tasas máximas, medidas de alivio y requisitos de cargo
/// con etiquetas humanas obtenidas por JOIN.
/// </summary>
public sealed class TasasAlivioYRequisitosRepositorio(FabricaConexiones fabrica) : IConsultarTasasAlivioYRequisitosRepositorio
{
    private const string SqlTasasMaximas = """
        SELECT t.tasa_maxima_id AS TasaMaximaId,
               t.segmento_id AS SegmentoId,
               s.codigo AS CodigoSegmento,
               s.nombre AS NombreSegmento,
               t.norma_id AS NormaId,
               n.numero AS NumeroNorma,
               n.titulo AS TituloNorma,
               CAST(t.tasa_efectiva_maxima AS TEXT) AS TasaEfectivaMaximaMillonesimas,
               CAST(t.vigente_desde AS TEXT) AS VigenteDesde,
               CAST(t.vigente_hasta AS TEXT) AS VigenteHasta
        FROM cre_tasa_maxima t
        JOIN cre_segmento_credito s ON s.segmento_id = t.segmento_id
        JOIN reg_norma n ON n.norma_id = t.norma_id
        WHERE @soloVigentes = 0
           OR (
               t.vigente_desde <= @fechaReferencia
               AND (t.vigente_hasta IS NULL OR t.vigente_hasta >= @fechaReferencia)
           )
        ORDER BY s.codigo, t.vigente_desde DESC, t.tasa_maxima_id
        LIMIT @tope;
        """;

    private const string SqlMedidasAlivio = """
        SELECT m.medida_id AS MedidaId,
               m.norma_id AS NormaId,
               n.numero AS NumeroNorma,
               n.titulo AS TituloNorma,
               m.codigo_reporte AS CodigoReporte,
               CAST(m.aplicable_desde AS TEXT) AS AplicableDesde,
               CAST(m.aplicable_hasta AS TEXT) AS AplicableHasta,
               CAST(m.reportar_hasta AS TEXT) AS ReportarHasta,
               CAST((
                   SELECT COUNT(*)
                   FROM cre_medida_alivio_territorio t
                   WHERE t.medida_id = m.medida_id
               ) AS TEXT) AS CantidadTerritorios,
               CAST(COALESCE((
                   SELECT group_concat(nombre, ', ' ORDER BY nombre)
                   FROM (
                       SELECT DISTINCT p.nombre AS nombre
                       FROM cre_medida_alivio_territorio t
                       JOIN reg_provincia p ON p.provincia_id = t.provincia_id
                       WHERE t.medida_id = m.medida_id
                   )
               ), '') AS TEXT) AS TerritoriosResumen
        FROM cre_medida_alivio m
        JOIN reg_norma n ON n.norma_id = m.norma_id
        WHERE @soloVigentes = 0
           OR (
               m.aplicable_desde <= @fechaReferencia
               AND (m.aplicable_hasta IS NULL OR m.aplicable_hasta >= @fechaReferencia)
           )
        ORDER BY m.aplicable_desde DESC, m.codigo_reporte, m.medida_id
        LIMIT @tope;
        """;

    private const string SqlRequisitosCargo = """
        SELECT r.requisito_id AS RequisitoId,
               r.grupo_id AS GrupoId,
               g.codigo AS CodigoGrupo,
               r.cargo AS Cargo,
               r.requisito AS Requisito,
               r.articulo_id AS ArticuloId,
               a.numero AS NumeroArticulo,
               a.norma_id AS NormaId,
               n.numero AS NumeroNorma,
               n.titulo AS TituloNorma,
               CAST(r.vigente_desde AS TEXT) AS VigenteDesde,
               CAST(r.vigente_hasta AS TEXT) AS VigenteHasta
        FROM reg_requisito_cargo r
        JOIN reg_grupo_caja g ON g.grupo_id = r.grupo_id
        JOIN reg_articulo_norma a ON a.articulo_id = r.articulo_id
        JOIN reg_norma n ON n.norma_id = a.norma_id
        WHERE @soloVigentes = 0
           OR (
               r.vigente_desde <= @fechaReferencia
               AND (r.vigente_hasta IS NULL OR r.vigente_hasta >= @fechaReferencia)
           )
        ORDER BY g.codigo, r.cargo, r.vigente_desde DESC, r.requisito_id
        LIMIT @tope;
        """;

    public async Task<TasasAlivioYRequisitosConsulta> Consultar(
        DateOnly fechaReferencia,
        bool soloVigentes,
        int limite = 500,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ct.ThrowIfCancellationRequested();

        var parametros = new
        {
            fechaReferencia = fechaReferencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            soloVigentes = soloVigentes ? 1 : 0,
            tope = Math.Clamp(limite <= 0 ? 500 : limite, 1, 500),
        };

        await using var conexion = fabrica.Abrir();
        await using var tx = conexion.BeginTransaction(deferred: true);
        var tasas = (await conexion.QueryAsync<FilaTasaMaxima>(
            new CommandDefinition(SqlTasasMaximas, parametros,
                transaction: tx, cancellationToken: ct)).ConfigureAwait(false))
            .AsList();
        var medidas = (await conexion.QueryAsync<FilaMedidaAlivio>(
            new CommandDefinition(SqlMedidasAlivio, parametros,
                transaction: tx, cancellationToken: ct)).ConfigureAwait(false))
            .AsList();
        var requisitos = (await conexion.QueryAsync<FilaRequisitoCargo>(
            new CommandDefinition(SqlRequisitosCargo, parametros,
                transaction: tx, cancellationToken: ct)).ConfigureAwait(false))
            .AsList();

        return new TasasAlivioYRequisitosConsulta(
            tasas.Select(static f => new TasaMaximaConsulta(
                f.TasaMaximaId, f.SegmentoId, f.CodigoSegmento, f.NombreSegmento,
                f.NormaId, f.NumeroNorma, f.TituloNorma,
                long.Parse(f.TasaEfectivaMaximaMillonesimas, CultureInfo.InvariantCulture),
                DateOnly.ParseExact(f.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                string.IsNullOrEmpty(f.VigenteHasta)
                    ? null
                    : DateOnly.ParseExact(f.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture))).ToArray(),
            medidas.Select(static f => new MedidaAlivioConsulta(
                f.MedidaId, f.NormaId, f.NumeroNorma, f.TituloNorma, f.CodigoReporte,
                DateOnly.ParseExact(f.AplicableDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                string.IsNullOrEmpty(f.AplicableHasta)
                    ? null
                    : DateOnly.ParseExact(f.AplicableHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                string.IsNullOrEmpty(f.ReportarHasta)
                    ? null
                    : DateOnly.ParseExact(f.ReportarHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                int.Parse(f.CantidadTerritorios, CultureInfo.InvariantCulture),
                f.TerritoriosResumen)).ToArray(),
            requisitos.Select(static f => new RequisitoCargoConsulta(
                f.RequisitoId, f.GrupoId, f.CodigoGrupo, f.Cargo, f.Requisito,
                f.ArticuloId, f.NumeroArticulo, f.NormaId, f.NumeroNorma, f.TituloNorma,
                DateOnly.ParseExact(f.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                string.IsNullOrEmpty(f.VigenteHasta)
                    ? null
                    : DateOnly.ParseExact(f.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture))).ToArray());
    }

    private sealed class FilaTasaMaxima
    {
        public Guid TasaMaximaId { get; init; }
        public Guid SegmentoId { get; init; }
        public string CodigoSegmento { get; init; } = string.Empty;
        public string NombreSegmento { get; init; } = string.Empty;
        public Guid NormaId { get; init; }
        public string NumeroNorma { get; init; } = string.Empty;
        public string TituloNorma { get; init; } = string.Empty;
        public string TasaEfectivaMaximaMillonesimas { get; init; } = string.Empty;
        public string VigenteDesde { get; init; } = string.Empty;
        public string? VigenteHasta { get; init; }
    }

    private sealed class FilaMedidaAlivio
    {
        public Guid MedidaId { get; init; }
        public Guid NormaId { get; init; }
        public string NumeroNorma { get; init; } = string.Empty;
        public string TituloNorma { get; init; } = string.Empty;
        public string CodigoReporte { get; init; } = string.Empty;
        public string AplicableDesde { get; init; } = string.Empty;
        public string? AplicableHasta { get; init; }
        public string? ReportarHasta { get; init; }
        public string CantidadTerritorios { get; init; } = "0";
        public string TerritoriosResumen { get; init; } = string.Empty;
    }

    private sealed class FilaRequisitoCargo
    {
        public Guid RequisitoId { get; init; }
        public Guid GrupoId { get; init; }
        public string CodigoGrupo { get; init; } = string.Empty;
        public string Cargo { get; init; } = string.Empty;
        public string Requisito { get; init; } = string.Empty;
        public Guid ArticuloId { get; init; }
        public string NumeroArticulo { get; init; } = string.Empty;
        public Guid NormaId { get; init; }
        public string NumeroNorma { get; init; } = string.Empty;
        public string TituloNorma { get; init; } = string.Empty;
        public string VigenteDesde { get; init; } = string.Empty;
        public string? VigenteHasta { get; init; }
    }
}
