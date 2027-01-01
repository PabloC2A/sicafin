using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Reportes;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Reportes;

/// <summary>Agrega indicadores de tablero directamente en SQLite sin materializar filas de negocio.</summary>
public sealed class TableroIndicadoresRepositorio : ITableroIndicadoresRepositorio
{
    private const string UsuarioActivoSql = "SELECT EXISTS(SELECT 1 FROM aud_usuario WHERE usuario_id = @usuarioId AND estado = 'ACTIVO' AND fecha_baja IS NULL);";

    /// <inheritdoc />
    public async Task<bool> UsuarioActivo(ITransaccionUnidadDeTrabajo tx, Guid usuarioId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        var activo = await tx.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
            UsuarioActivoSql,
            new { usuarioId = usuarioId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
        return activo == 1;
    }

    /// <inheritdoc />
    public async Task<TableroBloqueAgregado> ConsultarBloque(
        ITransaccionUnidadDeTrabajo tx,
        string bloque,
        Guid usuarioId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(bloque);

        if (bloque == "RANKING_AHORROS")
        {
            var totalAhorro = await tx.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
                "SELECT CAST(COALESCE(SUM(saldo_contable), 0) AS INTEGER) FROM aho_cuenta_ahorro WHERE estado = 'ACTIVA';",
                transaction: tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
            return new TableroBloqueAgregado(
                [new IndicadorTableroAgregado("TOTAL_AHORRO_RANKING", "Ahorro total activo", totalAhorro, "USD")],
                [],
                await ConsultarRanking(tx, ct).ConfigureAwait(false),
                []);
        }

        var sql = bloque switch
        {
            "TURNO_Y_PROYECCION" => """
                SELECT 'TURNOS_ABIERTOS' AS Clave, 'Turnos abiertos propios' AS Etiqueta,
                       CAST(COUNT(*) AS INTEGER) AS Valor, 'CONTEO' AS Unidad
                FROM tes_turno_caja WHERE cajero_id = @usuarioId AND estado = 'ABIERTO'
                UNION ALL
                SELECT 'SALDO_CAJA_ACTUAL', 'Saldo actual de caja', CAST(COALESCE(MAX(saldo_sistema), 0) AS INTEGER), 'USD'
                FROM tes_turno_caja WHERE cajero_id = @usuarioId AND estado = 'ABIERTO' AND fecha = @hasta
                UNION ALL
                SELECT 'OPERACIONES_DIA', 'Operaciones del día', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM tes_transaccion t JOIN tes_turno_caja c ON c.turno_id = t.turno_id
                WHERE c.cajero_id = @usuarioId AND t.estado = 'V' AND t.fecha_contable = @hasta
                UNION ALL
                SELECT 'INGRESOS_DIA', 'Entradas del día', CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE 0 END), 0) AS INTEGER), 'USD'
                FROM tes_transaccion t JOIN tes_turno_caja c ON c.turno_id = t.turno_id JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                WHERE c.cajero_id = @usuarioId AND t.estado = 'V' AND t.fecha_contable = @hasta
                UNION ALL
                SELECT 'SALIDAS_DIA', 'Salidas del día', CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'E' THEN t.valor ELSE 0 END), 0) AS INTEGER), 'USD'
                FROM tes_transaccion t JOIN tes_turno_caja c ON c.turno_id = t.turno_id JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                WHERE c.cajero_id = @usuarioId AND t.estado = 'V' AND t.fecha_contable = @hasta
                UNION ALL
                SELECT 'CIERRES_PENDIENTES', 'Turnos abiertos de días anteriores', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM tes_turno_caja WHERE cajero_id = @usuarioId AND estado = 'ABIERTO' AND fecha < @hasta
                UNION ALL
                SELECT 'PROYECCION_7_DIAS', 'Proyección de caja a 7 días',
                       CAST(COALESCE((SELECT saldo_sistema FROM tes_turno_caja
                           WHERE cajero_id = @usuarioId AND estado = 'ABIERTO' AND fecha = @hasta
                           ORDER BY turno_id LIMIT 1), 0) + 7.0 * COALESCE((
                           SELECT SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE -t.valor END) / 30.0
                           FROM tes_transaccion t JOIN tes_turno_caja c ON c.turno_id = t.turno_id
                           JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                           WHERE c.cajero_id = @usuarioId AND t.estado = 'V' AND t.fecha_contable BETWEEN date(@hasta, '-29 days') AND @hasta
                       ), 0) AS INTEGER), 'USD';
                """,
            "SUPERVISION_CAJA" => """
                SELECT 'TURNOS_ABIERTOS' AS Clave, 'Turnos abiertos' AS Etiqueta,
                       CAST(COUNT(*) AS INTEGER) AS Valor, 'CONTEO' AS Unidad
                FROM tes_turno_caja WHERE estado = 'ABIERTO'
                UNION ALL
                SELECT 'DOBLE_FIRMA_PENDIENTE', 'Solicitudes de doble firma pendientes', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM aud_solicitud_aprobacion WHERE estado = 'PENDIENTE';
                """,
            "SOCIOS" => """
                SELECT 'SOCIOS_ACTIVOS' AS Clave, 'Socios activos' AS Etiqueta,
                       CAST(COUNT(*) AS INTEGER) AS Valor, 'CONTEO' AS Unidad
                FROM per_socio WHERE estado = 'ACTIVO'
                UNION ALL
                SELECT 'ALTAS_PERIODO', 'Altas del período', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM per_socio WHERE fecha_ingreso BETWEEN @desde AND @hasta;
                """,
            "RESUMEN_CARTERA" => """
                SELECT 'AHORRO_ACTIVO' AS Clave, 'Ahorro en cuentas activas' AS Etiqueta,
                       CAST(COALESCE(SUM(saldo_contable), 0) AS INTEGER) AS Valor, 'USD' AS Unidad
                FROM aho_cuenta_ahorro WHERE estado = 'ACTIVA'
                UNION ALL
                SELECT 'CAPITAL_PENDIENTE', 'Capital pendiente', CAST(COALESCE(SUM(saldo_capital), 0) AS INTEGER), 'USD'
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE')
                UNION ALL
                SELECT 'CARTERA_VENCIDA', 'Cartera vencida', CAST(COALESCE(SUM(capital_vencido), 0) AS INTEGER), 'USD'
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE');
                """,
            "FLUJO_FINANCIERO" => """
                SELECT 'ENTRADAS' AS Clave, 'Entradas' AS Etiqueta, CAST(COALESCE(SUM(t.valor), 0) AS INTEGER) AS Valor, 'USD' AS Unidad
                FROM tes_transaccion t JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                WHERE t.estado = 'V' AND t.fecha_contable BETWEEN @desde AND @hasta AND tt.naturaleza = 'I'
                UNION ALL
                SELECT 'SALIDAS', 'Salidas', CAST(COALESCE(SUM(t.valor), 0) AS INTEGER), 'USD'
                FROM tes_transaccion t JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                WHERE t.estado = 'V' AND t.fecha_contable BETWEEN @desde AND @hasta AND tt.naturaleza = 'E'
                UNION ALL
                SELECT 'FLUJO_NETO', 'Flujo neto',
                       CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE -t.valor END), 0) AS INTEGER), 'USD'
                FROM tes_transaccion t JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                WHERE t.estado = 'V' AND t.fecha_contable BETWEEN @desde AND @hasta;
                """,
            "MORA_Y_VENCIMIENTOS" => """
                SELECT 'DEUDA_MORA' AS Clave, 'Deuda de créditos en mora' AS Etiqueta, CAST(COALESCE(SUM(capital_vencido), 0) AS INTEGER) AS Valor, 'USD' AS Unidad
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') AND dias_mora > 0
                UNION ALL
                SELECT 'CREDITOS_MORA', 'Créditos en mora', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') AND dias_mora > 0
                UNION ALL
                SELECT 'DIAS_MORA_PROMEDIO', 'Promedio de días de atraso', CAST(COALESCE(AVG(dias_mora), 0) AS INTEGER), 'DIAS'
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') AND dias_mora > 0
                UNION ALL
                SELECT 'SOCIOS_EN_MORA_BPS', 'Socios en mora sobre el padrón',
                       CAST(CASE WHEN (SELECT COUNT(*) FROM per_socio WHERE estado = 'ACTIVO') = 0 THEN 0
                            ELSE 10000.0 * COUNT(DISTINCT c.socio_id) / (SELECT COUNT(*) FROM per_socio WHERE estado = 'ACTIVO') END AS INTEGER), 'BPS'
                FROM cre_credito c WHERE c.estado IN ('CONCEDIDO', 'VIGENTE') AND c.dias_mora > 0
                UNION ALL
                SELECT 'VENCIMIENTOS_7_DIAS', 'Vencimientos próximos 7 días', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') AND fecha_vencimiento BETWEEN @hasta AND date(@hasta, '+7 days');
                """,
            "CONTABILIDAD_Y_TESORERIA" => """
                SELECT 'PERIODOS_ABIERTOS' AS Clave, 'Períodos contables abiertos' AS Etiqueta,
                       CAST(COUNT(*) AS INTEGER) AS Valor, 'CONTEO' AS Unidad
                FROM con_periodo_contable WHERE estado = 'ABIERTO'
                UNION ALL
                SELECT 'ASIENTOS_PENDIENTES', 'Asientos pendientes', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM con_asiento_contable WHERE estado = 'BORRADOR'
                UNION ALL
                SELECT 'INVERSIONES_POR_VENCER', 'Inversiones por vencer', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM tes_inversion WHERE estado = 'VIGENTE' AND vencimiento BETWEEN @desde AND @hasta;
                """,
            "CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD" => """
                SELECT 'ALERTAS_CUMPLIMIENTO_ABIERTAS' AS Clave, 'Alertas de cumplimiento abiertas' AS Etiqueta,
                       CAST(COUNT(*) AS INTEGER) AS Valor, 'CONTEO' AS Unidad
                FROM reg_alerta_cumplimiento WHERE estado = 'ABIERTA'
                UNION ALL
                SELECT 'ALERTAS_LAVADO_ABIERTAS', 'Alertas de lavado abiertas', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM pla_alerta_lavado WHERE estado = 'PENDIENTE'
                UNION ALL
                SELECT 'ROS_PENDIENTES', 'ROS pendientes de envío', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM pla_reporte_ros WHERE fecha_envio IS NULL
                UNION ALL
                SELECT 'DERECHOS_PENDIENTES', 'Derechos del titular pendientes', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM aud_solicitud_derecho_datos WHERE respondida IS NULL
                UNION ALL
                SELECT 'INCIDENTES_ABIERTOS', 'Incidentes de seguridad abiertos', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM aud_incidente_seguridad WHERE cerrado = 0
                UNION ALL
                SELECT 'HALLAZGOS_ABIERTOS', 'Planes de acción abiertos', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM aud_plan_accion WHERE estado IN ('PENDIENTE', 'EN_CURSO')
                UNION ALL
                SELECT 'USUARIOS_ACTIVOS', 'Usuarios activos', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM aud_usuario WHERE estado = 'ACTIVO' AND fecha_baja IS NULL
                UNION ALL
                SELECT 'SUPLENCIAS_VIGENTES', 'Suplencias vigentes', CAST(COUNT(*) AS INTEGER), 'CONTEO'
                FROM aud_suplencia_rol WHERE estado = 'VIGENTE' AND desde <= @hasta AND hasta >= @hasta;
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(bloque)),
        };

        var resultados = await tx.Conexion.QueryAsync<IndicadorTableroAgregado>(new CommandDefinition(
            sql,
            new
            {
                usuarioId = usuarioId.ToString("D"),
                desde = desde.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                hasta = hasta.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
        var indicadores = resultados.AsList();
        var series = await ConsultarSeries(tx, bloque, desde, hasta, ct).ConfigureAwait(false);
        var tramos = bloque == "MORA_Y_VENCIMIENTOS"
            ? await ConsultarTramosMora(tx, ct).ConfigureAwait(false)
            : [];
        return new TableroBloqueAgregado(indicadores, series, [], tramos);
    }

    private static async Task<IReadOnlyList<SerieTableroAgregada>> ConsultarSeries(
        ITransaccionUnidadDeTrabajo tx,
        string bloque,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct)
    {
        var diasRango = hasta.DayNumber - desde.DayNumber;
        var sql = bloque switch
        {
            "SOCIOS" => diasRango <= 31
                ? """
                  SELECT Etiqueta, Valor FROM (
                      SELECT fecha_ingreso AS Etiqueta, CAST(COUNT(*) AS INTEGER) AS Valor
                      FROM per_socio WHERE fecha_ingreso BETWEEN @desde AND @hasta
                      GROUP BY fecha_ingreso ORDER BY Etiqueta DESC LIMIT 12
                  ) ORDER BY Etiqueta;
                  """
                : diasRango <= 180
                    ? """
                      SELECT Etiqueta, Valor FROM (
                          SELECT strftime('%Y-W%W', fecha_ingreso) AS Etiqueta, CAST(COUNT(*) AS INTEGER) AS Valor
                          FROM per_socio WHERE fecha_ingreso BETWEEN @desde AND @hasta
                          GROUP BY strftime('%Y-W%W', fecha_ingreso) ORDER BY Etiqueta DESC LIMIT 12
                      ) ORDER BY Etiqueta;
                      """
                    : """
                      SELECT Etiqueta, Valor FROM (
                          SELECT substr(fecha_ingreso, 1, 7) AS Etiqueta, CAST(COUNT(*) AS INTEGER) AS Valor
                          FROM per_socio WHERE fecha_ingreso BETWEEN @desde AND @hasta
                          GROUP BY substr(fecha_ingreso, 1, 7) ORDER BY Etiqueta DESC LIMIT 12
                      ) ORDER BY Etiqueta;
                      """,
            "RESUMEN_CARTERA" => """
                SELECT Etiqueta, Valor FROM (
                    SELECT substr(fecha_desembolso, 1, 7) AS Etiqueta, CAST(COALESCE(SUM(monto), 0) AS INTEGER) AS Valor
                    FROM cre_credito WHERE fecha_desembolso IS NOT NULL AND fecha_desembolso BETWEEN date(@hasta, '-11 months', 'start of month') AND @hasta
                    GROUP BY substr(fecha_desembolso, 1, 7) ORDER BY Etiqueta DESC LIMIT 12
                ) ORDER BY Etiqueta;
                """,
            "FLUJO_FINANCIERO" => diasRango <= 31
                ? """
                  SELECT Etiqueta, Valor, ValorSecundario, ValorTerciario FROM (
                      SELECT t.fecha_contable AS Etiqueta,
                             CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE 0 END), 0) AS INTEGER) AS Valor,
                             CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'E' THEN t.valor ELSE 0 END), 0) AS INTEGER) AS ValorSecundario,
                             CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE -t.valor END), 0) AS INTEGER) AS ValorTerciario
                      FROM tes_transaccion t JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                      WHERE t.estado = 'V' AND t.fecha_contable BETWEEN @desde AND @hasta
                      GROUP BY t.fecha_contable ORDER BY Etiqueta DESC LIMIT 12
                  ) ORDER BY Etiqueta;
                  """
                : diasRango <= 180
                    ? """
                      SELECT Etiqueta, Valor, ValorSecundario, ValorTerciario FROM (
                          SELECT strftime('%Y-W%W', t.fecha_contable) AS Etiqueta,
                                 CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE 0 END), 0) AS INTEGER) AS Valor,
                                 CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'E' THEN t.valor ELSE 0 END), 0) AS INTEGER) AS ValorSecundario,
                                 CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE -t.valor END), 0) AS INTEGER) AS ValorTerciario
                          FROM tes_transaccion t JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                          WHERE t.estado = 'V' AND t.fecha_contable BETWEEN @desde AND @hasta
                          GROUP BY strftime('%Y-W%W', t.fecha_contable) ORDER BY Etiqueta DESC LIMIT 12
                      ) ORDER BY Etiqueta;
                      """
                    : """
                      SELECT Etiqueta, Valor, ValorSecundario, ValorTerciario FROM (
                          SELECT substr(t.fecha_contable, 1, 7) AS Etiqueta,
                                 CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE 0 END), 0) AS INTEGER) AS Valor,
                                 CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'E' THEN t.valor ELSE 0 END), 0) AS INTEGER) AS ValorSecundario,
                                 CAST(COALESCE(SUM(CASE WHEN tt.naturaleza = 'I' THEN t.valor ELSE -t.valor END), 0) AS INTEGER) AS ValorTerciario
                          FROM tes_transaccion t JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
                          WHERE t.estado = 'V' AND t.fecha_contable BETWEEN @desde AND @hasta
                          GROUP BY substr(t.fecha_contable, 1, 7) ORDER BY Etiqueta DESC LIMIT 12
                      ) ORDER BY Etiqueta;
                      """,
            "CONTABILIDAD_Y_TESORERIA" => """
                SELECT Etiqueta, Valor, ValorSecundario FROM (
                    SELECT substr(a.fecha, 1, 7) AS Etiqueta,
                           CAST(SUM(CASE WHEN c.codigo LIKE '5%' THEN d.haber - d.debe ELSE 0 END) AS INTEGER) AS Valor,
                           CAST(SUM(CASE WHEN c.codigo LIKE '4%' THEN d.debe - d.haber ELSE 0 END) AS INTEGER) AS ValorSecundario
                    FROM con_asiento_contable a JOIN con_asiento_detalle d ON a.asiento_id = d.asiento_id
                    JOIN con_plan_cuenta c ON c.cuenta_contable_id = d.cuenta_contable_id
                    WHERE a.fecha BETWEEN date(@hasta, 'start of month', '-11 months') AND @hasta AND a.estado = 'APROBADO'
                      AND (c.codigo LIKE '4%' OR c.codigo LIKE '5%')
                    GROUP BY substr(a.fecha, 1, 7) ORDER BY Etiqueta DESC LIMIT 12
                ) ORDER BY Etiqueta;
                """,
            "CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD" => """
                SELECT estado AS Etiqueta, CAST(COUNT(*) AS INTEGER) AS Valor
                FROM reg_alerta_cumplimiento GROUP BY estado ORDER BY estado LIMIT 6;
                """,
            _ => string.Empty,
        };
        var (clave, titulo, tipo, unidad) = bloque switch
        {
            "SOCIOS" => ("ALTAS", "Altas de socios", "LINEA", "CONTEO"),
            "RESUMEN_CARTERA" => ("DESEMBOLSOS", "Desembolsos por mes", "LINEA", "USD"),
            "FLUJO_FINANCIERO" => ("FLUJO", "Flujo de caja del período", "COMPARATIVA", "USD"),
            "CONTABILIDAD_Y_TESORERIA" => ("INGRESOS_GASTOS", "Ingresos vs. Gastos mensuales", "COMPARATIVA", "USD"),
            "CUMPLIMIENTO_GOBIERNO_Y_SEGURIDAD" => ("ALERTAS_ESTADO", "Alertas por estado", "DONA", "CONTEO"),
            _ => (string.Empty, string.Empty, string.Empty, string.Empty),
        };
        if (string.IsNullOrEmpty(sql))
        {
            return [];
        }

        var puntosLista = (await tx.Conexion.QueryAsync<FilaPunto>(new CommandDefinition(
            sql,
            new { desde = desde.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), hasta = hasta.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).AsList();
        var salida = new List<SerieTableroAgregada>();
        if (bloque == "FLUJO_FINANCIERO")
        {
            long acumulado = 0;
            var evolucion = new List<PuntoTableroAgregado>(puntosLista.Count);
            foreach (var p in puntosLista)
            {
                acumulado += p.ValorTerciario;
                evolucion.Add(new PuntoTableroAgregado(p.Etiqueta, Math.Max(0L, acumulado), p.Valor, p.ValorSecundario));
            }
            salida.Add(new SerieTableroAgregada("EVOLUCION_FLUJO", "Evolución del flujo de caja", "LINEA", "USD", evolucion));
        }

        salida.Add(new SerieTableroAgregada(
            clave,
            titulo,
            tipo,
            unidad,
            puntosLista.Select(p => new PuntoTableroAgregado(p.Etiqueta, p.Valor, p.ValorSecundario, p.ValorTerciario)).ToArray()));
        if (bloque is "SOCIOS" or "RESUMEN_CARTERA")
        {
            var sqlCategoria = bloque == "SOCIOS"
                ? "SELECT estado AS Etiqueta, CAST(COUNT(*) AS INTEGER) AS Valor FROM per_socio GROUP BY estado ORDER BY estado LIMIT 6;"
                : "SELECT estado_cartera AS Etiqueta, CAST(COALESCE(SUM(saldo_capital), 0) AS INTEGER) AS Valor FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') GROUP BY estado_cartera ORDER BY estado_cartera LIMIT 6;";
            var categorias = await tx.Conexion.QueryAsync<FilaPunto>(new CommandDefinition(
                sqlCategoria,
                transaction: tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
            salida.Add(new SerieTableroAgregada(
                bloque == "SOCIOS" ? "COMPOSICION_SOCIOS" : "COMPOSICION_CARTERA",
                bloque == "SOCIOS" ? "Composición de socios por estado" : "Composición de la cartera por estado",
                "DONA",
                bloque == "SOCIOS" ? "CONTEO" : "USD",
                categorias.Select(p => new PuntoTableroAgregado(p.Etiqueta, p.Valor)).ToArray()));
            if (bloque == "RESUMEN_CARTERA")
            {
                var calidad = await tx.Conexion.QueryAsync<FilaPunto>(new CommandDefinition(
                    "SELECT estado_cartera AS Etiqueta, CAST(COUNT(*) AS INTEGER) AS Valor FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') GROUP BY estado_cartera ORDER BY estado_cartera LIMIT 6;",
                    transaction: tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
                salida.Add(new SerieTableroAgregada(
                    "CALIDAD_CARTERA",
                    "Calidad de la cartera",
                    "DONA",
                    "CONTEO",
                    calidad.Select(p => new PuntoTableroAgregado(p.Etiqueta, p.Valor)).ToArray()));

                var capitalPorProducto = await tx.Conexion.QueryAsync<FilaPunto>(new CommandDefinition(
                    """
                    WITH montos AS (
                        SELECT p.nombre AS Categoria, CAST(COALESCE(SUM(c.saldo_capital), 0) AS INTEGER) AS Valor
                        FROM cre_credito c JOIN cre_producto_credito p ON p.producto_id = c.producto_id
                        WHERE c.estado IN ('CONCEDIDO', 'VIGENTE') GROUP BY p.producto_id, p.nombre
                    ), ordenados AS (
                        SELECT Categoria, Valor, ROW_NUMBER() OVER (ORDER BY Valor DESC, Categoria) AS Posicion FROM montos
                    )
                    SELECT CASE WHEN Posicion <= 5 THEN Categoria ELSE 'Otros' END AS Etiqueta,
                           CAST(SUM(Valor) AS INTEGER) AS Valor
                    FROM ordenados GROUP BY CASE WHEN Posicion <= 5 THEN Categoria ELSE 'Otros' END
                    ORDER BY CASE WHEN Etiqueta = 'Otros' THEN 1 ELSE 0 END, Valor DESC LIMIT 6;
                    """,
                    transaction: tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
                salida.Add(new SerieTableroAgregada(
                    "CAPITAL_POR_PRODUCTO",
                    "Capital por producto",
                    "BARRAS",
                    "USD",
                    capitalPorProducto.Select(p => new PuntoTableroAgregado(p.Etiqueta, p.Valor)).ToArray()));

                var recuperacion = await tx.Conexion.QueryAsync<FilaPunto>(new CommandDefinition(
                    """
                    SELECT 'Capital pagado' AS Etiqueta, CAST(COALESCE(SUM(capital_pagado), 0) AS INTEGER) AS Valor
                    FROM cre_cuota_credito
                    UNION ALL
                    SELECT 'Capital pendiente', CAST(COALESCE(SUM(MAX(capital - capital_pagado, 0)), 0) AS INTEGER)
                    FROM cre_cuota_credito;
                    """,
                    transaction: tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
                salida.Add(new SerieTableroAgregada(
                    "RECUPERACION_CRONOGRAMA",
                    "Recuperación del cronograma",
                    "DONA",
                    "USD",
                    recuperacion.Select(p => new PuntoTableroAgregado(p.Etiqueta, p.Valor)).ToArray()));

                var calificacion = await tx.Conexion.QueryAsync<FilaPunto>(new CommandDefinition(
                    """
                    WITH montos AS (
                        SELECT categoria AS Categoria, CAST(COALESCE(SUM(saldo), 0) AS INTEGER) AS Valor
                        FROM cre_informe_calificacion_linea
                        WHERE tipo_activo = 'CARTERA'
                          AND informe_calificacion_id = (SELECT informe_calificacion_id FROM cre_informe_calificacion ORDER BY fecha_corte DESC LIMIT 1)
                        GROUP BY categoria
                    ), ordenados AS (
                        SELECT Categoria, Valor, ROW_NUMBER() OVER (ORDER BY Valor DESC, Categoria) AS Posicion FROM montos
                    )
                    SELECT CASE WHEN Posicion <= 5 THEN Categoria ELSE 'Otros' END AS Etiqueta,
                           CAST(SUM(Valor) AS INTEGER) AS Valor
                    FROM ordenados GROUP BY CASE WHEN Posicion <= 5 THEN Categoria ELSE 'Otros' END
                    ORDER BY CASE WHEN Etiqueta = 'Otros' THEN 1 ELSE 0 END, Valor DESC LIMIT 6;
                    """,
                    transaction: tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
                if (calificacion.Any())
                {
                    salida.Add(new SerieTableroAgregada(
                        "DISTRIBUCION_CALIFICACION",
                        "Distribución por calificación",
                        "BARRAS",
                        "USD",
                        calificacion.Select(p => new PuntoTableroAgregado(p.Etiqueta, p.Valor)).ToArray()));
                }
            }
        }

        return salida;
    }

    private static async Task<IReadOnlyList<FilaRankingAgregada>> ConsultarRanking(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(ROW_NUMBER() OVER (ORDER BY SUM(a.saldo_contable) DESC, s.socio_id) AS INTEGER) AS Posicion,
                   COALESCE(p.razon_social, trim(p.nombres || ' ' || p.apellidos)) AS Nombre,
                   CAST(SUM(a.saldo_contable) AS INTEGER) AS MontoCentavos
            FROM aho_cuenta_ahorro a JOIN per_socio s ON s.socio_id = a.socio_id
            JOIN per_persona p ON p.persona_id = s.persona_id
            WHERE a.estado = 'ACTIVA' GROUP BY s.socio_id, p.razon_social, p.nombres, p.apellidos
            ORDER BY MontoCentavos DESC, s.socio_id LIMIT 5;
            """;
        var rows = await tx.Conexion.QueryAsync<FilaRankingAgregada>(new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return rows.AsList();
    }

    private static async Task<IReadOnlyList<TramoMoraAgregado>> ConsultarTramosMora(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct)
    {
        const string sql = """
            WITH mora AS (
                SELECT CASE WHEN dias_mora BETWEEN 1 AND 30 THEN '1–30'
                            WHEN dias_mora BETWEEN 31 AND 60 THEN '31–60'
                            WHEN dias_mora BETWEEN 61 AND 90 THEN '61–90' ELSE '>90' END AS Rango,
                       COUNT(*) AS Creditos, COALESCE(SUM(capital_vencido), 0) AS Monto
                FROM cre_credito WHERE estado IN ('CONCEDIDO', 'VIGENTE') AND dias_mora > 0
                GROUP BY CASE WHEN dias_mora BETWEEN 1 AND 30 THEN '1–30'
                              WHEN dias_mora BETWEEN 31 AND 60 THEN '31–60'
                              WHEN dias_mora BETWEEN 61 AND 90 THEN '61–90' ELSE '>90' END
            ), total AS (SELECT COALESCE(SUM(Creditos), 0) AS Creditos FROM mora)
            SELECT m.Rango, CAST(m.Creditos AS INTEGER) AS Creditos,
                   CAST(m.Monto AS INTEGER) AS MontoCentavos,
                   CAST(CASE WHEN total.Creditos = 0 THEN 0 ELSE 10000.0 * m.Creditos / total.Creditos END AS INTEGER) AS PorcentajeBps,
                   CASE m.Rango WHEN '1–30' THEN 'advertencia' WHEN '31–60' THEN 'advertencia'
                                WHEN '61–90' THEN 'error' ELSE 'error' END AS Severidad
            FROM mora m CROSS JOIN total
            ORDER BY CASE m.Rango WHEN '1–30' THEN 1 WHEN '31–60' THEN 2 WHEN '61–90' THEN 3 ELSE 4 END;
            """;
        var rows = await tx.Conexion.QueryAsync<TramoMoraAgregado>(new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return rows.AsList();
    }

    private sealed class FilaPunto
    {
        public string Etiqueta { get; init; } = string.Empty;
        public long Valor { get; init; }
        public long ValorSecundario { get; init; }
        public long ValorTerciario { get; init; }
    }
}
