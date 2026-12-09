using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ProductoFinanciero"/> (<c>cmp_producto_financiero</c>)
/// y <see cref="EvaluacionRiesgoProducto"/> (<c>pla_evaluacion_riesgo_producto</c>, ADR-035).
/// </summary>
public sealed class ProductoFinancieroRepositorio : IProductoFinancieroRepositorio
{
    private const string SqlSelectBase = """
        SELECT p.producto_id AS ProductoId,
               p.tipo AS Tipo,
               p.codigo AS Codigo,
               p.nombre AS Nombre,
               p.estado AS Estado,
               p.monto_minimo_apertura AS MontoMinimoAperturaCentavos,
               p.resolucion_id AS ResolucionId,
               p.evaluacion_riesgo_id AS EvaluacionRiesgoId,
               p.vigente_desde AS VigenteDesde,
               p.vigente_hasta AS VigenteHasta,
               e.riesgos_identificados AS RiesgosIdentificados,
               e.nivel_riesgo AS NivelRiesgo,
               e.controles AS Controles,
               e.fecha AS FechaEvaluacion,
               e.resolucion_id AS EvaluacionResolucionId
        FROM cmp_producto_financiero p
        LEFT JOIN pla_evaluacion_riesgo_producto e
          ON e.evaluacion_riesgo_id = p.evaluacion_riesgo_id
        """;

    /// <summary>
    /// Verifica si una resolución registrada en D4 Gobernanza habilita actos sobre productos de ahorro
    /// conforme a <c>SEPS-2025-0148</c> Arts. 30, 31 y 35 (alineado al contrato de persistencia D4 de PR #63):
    /// <list type="bullet">
    /// <item>Órgano competente: <c>GOBIERNO</c> (Asamblea) o <c>DIRECTIVO</c>.</item>
    /// <item>Sesión no informativa (<c>clase &lt;&gt; 'INFORMATIVA'</c>), con <c>quorum = 1</c> y cuórum estructural verificado: unipersonal (<c>1/1</c>) o colegiado con mayoría absoluta de habilitados (<c>presentes * 2 &gt; socios_habilitados</c>), rechazando 2.ª convocatoria sin mayoría de asistentes.</item>
    /// <item>Adopción por mayoría favorable (<c>votos_favor * 2 &gt; presentes</c> y <c>votos_favor &gt; votos_contra</c>) o empate exacto dirimido por la presidencia humana con evidencia auditable en <c>aud_comando_procesado</c> (<c>operacion = 'ADOPTAR_RESOLUCION'</c>, <c>entidad_tabla = 'gob_resolucion_organo'</c>, <c>$.votoDirimentePresidente = true</c>).</item>
    /// <item>Materia pertinente en esquema SQLite v3: <c>REGLAMENTO</c> (alta, suspensión o retiro) o <c>TASAS</c> (tasa y condiciones tarifarias).</item>
    /// </list>
    /// Bajo <c>DEC-43</c>, la verificación material de que el texto sustantivo de la resolución elegida corresponde
    /// al producto y decisión concreta permanece bajo responsabilidad humana del Representante Legal al seleccionarla
    /// desde D4 Gobernanza en <c>PantallaNormativa</c>, sin interpretar texto libre ni alterar el esquema.
    /// </summary>
    public async Task<bool> EsResolucionDeOrganoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM gob_resolucion_organo r
                JOIN gob_sesion s ON s.sesion_id = r.sesion_id
                JOIN gob_organo o ON o.organo_id = s.organo_id
                WHERE r.resolucion_id = @resolucionId
                  AND o.tipo IN ('GOBIERNO', 'DIRECTIVO')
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
                  AND r.materia IN ('TASAS', 'REGLAMENTO')
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { resolucionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct)
    {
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

    public async Task<bool> ExisteProductoAhorroActivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid? excluirProductoId,
        CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cmp_producto_financiero
                WHERE tipo = 'AHORRO'
                  AND estado = 'ACTIVO'
                  AND (@excluirProductoId IS NULL OR producto_id <> @excluirProductoId)
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { excluirProductoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    public async Task<ProductoFinanciero?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct)
    {
        const string sql = $"{SqlSelectBase}\nWHERE p.producto_id = @productoId;";
        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaProducto>(new CommandDefinition(
            sql,
            new { productoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    public async Task<IReadOnlyList<ProductoFinanciero>> ListarAhorro(
        ITransaccionUnidadDeTrabajo tx,
        bool soloActivos,
        CancellationToken ct)
    {
        const string sql = """
            SELECT p.producto_id AS ProductoId,
                   p.tipo AS Tipo,
                   p.codigo AS Codigo,
                   p.nombre AS Nombre,
                   p.estado AS Estado,
                   p.monto_minimo_apertura AS MontoMinimoAperturaCentavos,
                   p.resolucion_id AS ResolucionId,
                   p.evaluacion_riesgo_id AS EvaluacionRiesgoId,
                   p.vigente_desde AS VigenteDesde,
                   p.vigente_hasta AS VigenteHasta,
                   e.riesgos_identificados AS RiesgosIdentificados,
                   e.nivel_riesgo AS NivelRiesgo,
                   e.controles AS Controles,
                   e.fecha AS FechaEvaluacion,
                   e.resolucion_id AS EvaluacionResolucionId
            FROM cmp_producto_financiero p
            LEFT JOIN pla_evaluacion_riesgo_producto e
              ON e.evaluacion_riesgo_id = p.evaluacion_riesgo_id
            WHERE p.tipo = 'AHORRO'
              AND (@soloActivos = 0 OR p.estado = 'ACTIVO')
            ORDER BY p.vigente_desde DESC, p.codigo ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaProducto>(new CommandDefinition(
            sql,
            new { soloActivos = soloActivos ? 1 : 0 },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    public Task Insertar(ITransaccionUnidadDeTrabajo tx, ProductoFinanciero producto, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura,
                resolucion_id, evaluacion_riesgo_id, vigente_desde, vigente_hasta
            ) VALUES (
                @ProductoId, @Tipo, @Codigo, @Nombre, 'EN_EVALUACION', @MontoMinimoAperturaCentavos,
                @ResolucionId, NULL, @VigenteDesde, NULL
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                producto.ProductoId,
                Tipo = producto.TipoComoTexto(),
                producto.Codigo,
                producto.Nombre,
                MontoMinimoAperturaCentavos = producto.MontoMinimoApertura.Centavos,
                producto.ResolucionId,
                producto.VigenteDesde,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    public Task InsertarEvaluacionRiesgo(
        ITransaccionUnidadDeTrabajo tx,
        EvaluacionRiesgoProducto evaluacion,
        CancellationToken ct)
    {
        const string sql = """
            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo,
                controles, resolucion_id, fecha
            ) VALUES (
                @EvaluacionRiesgoId, @ProductoId, @RiesgosIdentificados, @NivelRiesgo,
                @Controles, @ResolucionId, @Fecha
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                evaluacion.EvaluacionRiesgoId,
                evaluacion.ProductoId,
                evaluacion.RiesgosIdentificados,
                NivelRiesgo = evaluacion.NivelComoTexto(),
                evaluacion.Controles,
                evaluacion.ResolucionId,
                evaluacion.Fecha,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    public Task AsignarEvaluacionRiesgo(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        Guid evaluacionRiesgoId,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE cmp_producto_financiero
            SET evaluacion_riesgo_id = @evaluacionRiesgoId
            WHERE producto_id = @productoId;
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { productoId, evaluacionRiesgoId },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <summary>
    /// Actualiza estado, <c>resolucion_id</c> de la decisión vigente, <c>evaluacion_riesgo_id</c> y cierre
    /// opcional <c>vigente_hasta</c>. El disparador <c>trg_cmp_producto_financiero__versionado</c> mantiene
    /// inmutables las columnas de definición y permite actualizar <c>resolucion_id</c>, mientras
    /// <c>trg_cmp_producto_financiero__aud_update</c> registra el par anterior/nuevo en <c>aud_bitacora_auditoria</c>.
    /// </summary>
    public Task ActualizarEstado(ITransaccionUnidadDeTrabajo tx, ProductoFinanciero producto, CancellationToken ct)
    {
        if (producto.VigenteHasta is { } vigenteHasta)
        {
            const string sqlConCierre = """
                UPDATE cmp_producto_financiero
                SET estado = @Estado,
                    resolucion_id = @ResolucionId,
                    evaluacion_riesgo_id = @EvaluacionRiesgoId,
                    vigente_hasta = @VigenteHasta
                WHERE producto_id = @ProductoId;
                """;

            return tx.Conexion.ExecuteAsync(new CommandDefinition(
                sqlConCierre,
                new
                {
                    producto.ProductoId,
                    Estado = producto.EstadoComoTexto(),
                    producto.ResolucionId,
                    producto.EvaluacionRiesgoId,
                    VigenteHasta = vigenteHasta,
                },
                tx.Transaccion,
                cancellationToken: ct));
        }

        const string sqlSinCierre = """
            UPDATE cmp_producto_financiero
            SET estado = @Estado,
                resolucion_id = @ResolucionId,
                evaluacion_riesgo_id = @EvaluacionRiesgoId
            WHERE producto_id = @ProductoId;
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sqlSinCierre,
            new
            {
                producto.ProductoId,
                Estado = producto.EstadoComoTexto(),
                producto.ResolucionId,
                producto.EvaluacionRiesgoId,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    private static ProductoFinanciero Mapear(FilaProducto fila)
    {
        EvaluacionRiesgoProducto? evaluacion = null;
        if (fila.EvaluacionRiesgoId is { } evalId &&
            fila.RiesgosIdentificados is not null &&
            fila.NivelRiesgo is not null &&
            fila.Controles is not null &&
            fila.FechaEvaluacion is { } fechaEval)
        {
            evaluacion = EvaluacionRiesgoProducto.Rehidratar(
                evalId,
                fila.ProductoId,
                fila.RiesgosIdentificados,
                fila.NivelRiesgo,
                fila.Controles,
                fechaEval,
                fila.EvaluacionResolucionId);
        }

        return ProductoFinanciero.Rehidratar(
            fila.ProductoId,
            fila.Tipo,
            fila.Codigo,
            fila.Nombre,
            fila.Estado,
            fila.MontoMinimoAperturaCentavos,
            fila.ResolucionId,
            fila.EvaluacionRiesgoId,
            evaluacion,
            fila.VigenteDesde,
            fila.VigenteHasta);
    }

    private sealed class FilaProducto
    {
        public Guid ProductoId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public long MontoMinimoAperturaCentavos { get; init; }
        public Guid? ResolucionId { get; init; }
        public Guid? EvaluacionRiesgoId { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public string? RiesgosIdentificados { get; init; }
        public string? NivelRiesgo { get; init; }
        public string? Controles { get; init; }
        public DateOnly? FechaEvaluacion { get; init; }
        public Guid? EvaluacionResolucionId { get; init; }
    }
}
