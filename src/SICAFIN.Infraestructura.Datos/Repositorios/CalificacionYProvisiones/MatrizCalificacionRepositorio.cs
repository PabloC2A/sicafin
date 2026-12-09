using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Inversiones;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CalificacionYProvisiones;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="MatrizCalificacion"/>
/// (<c>cre_matriz_calificacion</c>; <c>CU-D12.6</c>, <c>SCRUM-96</c>, <c>ADR-035</c>).
/// </summary>
public sealed class MatrizCalificacionRepositorio : IMatrizCalificacionRepositorio
{
    public MatrizCalificacionRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<MatrizCalificacion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid matrizCalificacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT matriz_calificacion_id AS MatrizCalificacionId,
                   articulo_id AS ArticuloId,
                   tipo_activo AS TipoActivo,
                   segmento_id AS SegmentoId,
                   categoria AS Categoria,
                   metodo AS Metodo,
                   dias_desde AS DiasDesde,
                   dias_hasta AS DiasHasta,
                   pct_minimo AS PctMinimo,
                   pct_maximo AS PctMaximo,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM cre_matriz_calificacion
            WHERE matriz_calificacion_id = @matrizCalificacionId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaMatriz>(new CommandDefinition(
            sql,
            new { matrizCalificacionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<MatrizCalificacion?> ObtenerAbierta(
        ITransaccionUnidadDeTrabajo tx,
        TipoActivoCalificacion tipoActivo,
        Guid? segmentoId,
        string categoria,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT matriz_calificacion_id AS MatrizCalificacionId,
                   articulo_id AS ArticuloId,
                   tipo_activo AS TipoActivo,
                   segmento_id AS SegmentoId,
                   categoria AS Categoria,
                   metodo AS Metodo,
                   dias_desde AS DiasDesde,
                   dias_hasta AS DiasHasta,
                   pct_minimo AS PctMinimo,
                   pct_maximo AS PctMaximo,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM cre_matriz_calificacion
            WHERE tipo_activo = @tipoActivo
              AND segmento_id IS @segmentoId
              AND categoria = @categoria
              AND vigente_hasta IS NULL
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaMatriz>(new CommandDefinition(
            sql,
            new
            {
                tipoActivo = TipoActivoTexto(tipoActivo),
                segmentoId = segmentoId is { } s ? s.ToString("D") : null,
                categoria = categoria.Trim().ToUpperInvariant(),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MatrizCalificacion>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        TipoActivoCalificacion? tipoActivo,
        Guid? segmentoId,
        bool soloVigentes,
        DateOnly fechaReferencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT matriz_calificacion_id AS MatrizCalificacionId,
                   articulo_id AS ArticuloId,
                   tipo_activo AS TipoActivo,
                   segmento_id AS SegmentoId,
                   categoria AS Categoria,
                   metodo AS Metodo,
                   dias_desde AS DiasDesde,
                   dias_hasta AS DiasHasta,
                   pct_minimo AS PctMinimo,
                   pct_maximo AS PctMaximo,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM cre_matriz_calificacion
            WHERE (@tipoActivo IS NULL OR tipo_activo = @tipoActivo)
              AND (@segmentoId IS NULL OR segmento_id = @segmentoId)
              AND (
                  @soloVigentes = 0
                  OR (vigente_desde <= @fechaRef AND (vigente_hasta IS NULL OR vigente_hasta >= @fechaRef))
              )
            ORDER BY tipo_activo ASC, segmento_id ASC, categoria ASC, vigente_desde DESC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaMatriz>(new CommandDefinition(
            sql,
            new
            {
                tipoActivo = tipoActivo is { } ta ? TipoActivoTexto(ta) : null,
                segmentoId = segmentoId is { } s ? s.ToString("D") : null,
                soloVigentes = soloVigentes ? 1 : 0,
                fechaRef = FormatearFecha(fechaReferencia),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        MatrizCalificacion matriz,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(matriz);

        const string sql = """
            INSERT INTO cre_matriz_calificacion (
                matriz_calificacion_id,
                articulo_id,
                tipo_activo,
                segmento_id,
                categoria,
                metodo,
                dias_desde,
                dias_hasta,
                pct_minimo,
                pct_maximo,
                vigente_desde,
                vigente_hasta,
                registrado_en)
            VALUES (
                @matrizCalificacionId,
                @articuloId,
                @tipoActivo,
                @segmentoId,
                @categoria,
                @metodo,
                @diasDesde,
                @diasHasta,
                @pctMinimo,
                @pctMaximo,
                @vigenteDesde,
                @vigenteHasta,
                @registradoEn);
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                matrizCalificacionId = matriz.MatrizCalificacionId,
                articuloId = matriz.ArticuloId,
                tipoActivo = matriz.TipoActivoComoTexto(),
                segmentoId = matriz.SegmentoId,
                categoria = matriz.Categoria,
                metodo = matriz.MetodoComoTexto(),
                diasDesde = matriz.DiasDesde,
                diasHasta = matriz.DiasHasta,
                pctMinimo = matriz.PctMinimo,
                pctMaximo = matriz.PctMaximo,
                vigenteDesde = FormatearFecha(matriz.VigenteDesde),
                vigenteHasta = matriz.VigenteHasta is { } h ? FormatearFecha(h) : null,
                registradoEn = FormatearUtc(matriz.RegistradoEnUtc),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo tx,
        Guid matrizCalificacionId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_matriz_calificacion
            SET vigente_hasta = @vigenteHasta
            WHERE matriz_calificacion_id = @matrizCalificacionId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                matrizCalificacionId,
                vigenteHasta = FormatearFecha(vigenteHasta),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM gob_resolucion_organo r
                JOIN gob_sesion s ON s.sesion_id = r.sesion_id
                JOIN gob_organo o ON o.organo_id = s.organo_id
                WHERE r.resolucion_id = @resolucionId
                  AND o.tipo = 'DIRECTIVO'
                  AND s.clase <> 'INFORMATIVA'
                  AND s.quorum = 1
                  AND (
                      (o.es_unipersonal = 1 AND s.socios_habilitados = 1 AND s.presentes = 1)
                      OR (o.es_unipersonal = 0 AND s.presentes * 2 > s.socios_habilitados)
                  )
                  AND (
                      (r.votos_favor * 2 > s.presentes AND r.votos_favor > r.votos_contra)
                      OR (
                          o.es_unipersonal = 0
                          AND r.votos_favor > 0
                          AND r.votos_favor = r.votos_contra
                          AND (r.votos_favor + 1) * 2 > s.presentes
                          AND EXISTS (
                              SELECT 1
                              FROM aud_comando_procesado cp
                              WHERE cp.operacion = 'ADOPTAR_RESOLUCION'
                                AND cp.entidad_tabla = 'gob_resolucion_organo'
                                AND cp.registro_id = r.resolucion_id
                                AND CASE
                                      WHEN json_valid(cp.resultado_json) = 1
                                      THEN json_extract(cp.resultado_json, '$.votoDirimentePresidente')
                                      ELSE 0
                                    END = 1
                          )
                      )
                  )
                  AND r.materia IN ('CREDITO', 'REGLAMENTO')
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { resolucionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArticuloVigente(
        ITransaccionUnidadDeTrabajo tx,
        Guid articuloId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM reg_articulo_norma
                WHERE articulo_id = @articuloId
                  AND estado_vigencia = 'VIGENTE'
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { articuloId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteSegmentoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid segmentoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cre_segmento_credito
                WHERE segmento_id = @segmentoId
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { segmentoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT fecha_negocio
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fechaTexto = await tx.Conexion.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            sql,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return DateOnly.TryParse(fechaTexto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : null;
    }

    private static MatrizCalificacion Mapear(FilaMatriz fila)
    {
        var tipoRes = MatrizCalificacion.ParsearTipoActivo(fila.TipoActivo);
        var metodoRes = MatrizCalificacion.ParsearMetodo(fila.Metodo);
        var registradoEn = DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        return MatrizCalificacion.Rehidratar(
            fila.MatrizCalificacionId,
            fila.ArticuloId,
            tipoRes.EsExito ? tipoRes.Valor : TipoActivoCalificacion.Cartera,
            fila.SegmentoId,
            fila.Categoria,
            metodoRes.EsExito ? metodoRes.Valor : MetodoCalificacion.DiasMora,
            fila.DiasDesde,
            fila.DiasHasta,
            fila.PctMinimo,
            fila.PctMaximo,
            fila.VigenteDesde,
            fila.VigenteHasta,
            registradoEn);
    }

    private static string TipoActivoTexto(TipoActivoCalificacion tipo) => tipo switch
    {
        TipoActivoCalificacion.Cartera => "CARTERA",
        TipoActivoCalificacion.CuentaPorCobrar => "CUENTA_POR_COBRAR",
        TipoActivoCalificacion.OtroActivo => "OTRO_ACTIVO",
        TipoActivoCalificacion.Inversion => "INVERSION",
        TipoActivoCalificacion.BienAdjudicado => "BIEN_ADJUDICADO",
        _ => "CARTERA",
    };

    private static string FormatearFecha(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatearUtc(DateTimeOffset valor) =>
        valor.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private sealed class FilaMatriz
    {
        public Guid MatrizCalificacionId { get; init; }
        public Guid ArticuloId { get; init; }
        public string TipoActivo { get; init; } = string.Empty;
        public Guid? SegmentoId { get; init; }
        public string Categoria { get; init; } = string.Empty;
        public string Metodo { get; init; } = string.Empty;
        public int? DiasDesde { get; init; }
        public int? DiasHasta { get; init; }
        public long PctMinimo { get; init; }
        public long PctMaximo { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public string RegistradoEn { get; init; } = string.Empty;
    }
}
