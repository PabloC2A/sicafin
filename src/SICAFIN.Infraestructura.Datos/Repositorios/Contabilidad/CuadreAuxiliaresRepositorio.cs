using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;

/// <summary>
/// Repositorio Dapper de solo lectura para Cuadrar auxiliares con la contabilidad
/// . Opera sobre la transacción <c>BEGIN IMMEDIATE</c> activa sin alterar estado.
/// </summary>
public sealed class CuadreAuxiliaresRepositorio : ICuadreAuxiliaresRepositorio
{
    private const string FuenteSaldoContable = "con_saldo_contable";
    private const string FuenteVistaCorte = "v_con_saldo_cuenta_corte";
    private const string FuenteMovimientoCuenta = "v_con_movimiento_cuenta";

    /// <inheritdoc />
    public async Task<PeriodoCorteContable?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.periodo_contable_id = @periodoContableId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(sql, new { periodoContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new PeriodoCorteContable(fila.PeriodoContableId, fila.Anio, fila.Mes, fila.Estado);
    }

    /// <inheritdoc />
    public async Task<PeriodoCorteContable?> ObtenerPeriodoPorFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE e.anio = @anio AND p.mes = @mes
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(
                sql,
                new { anio = fechaCorte.Year, mes = fechaCorte.Month },
                transaccion.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new PeriodoCorteContable(fila.PeriodoContableId, fila.Anio, fila.Mes, fila.Estado);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TransaccionSinAsiento>> ListarTransaccionesSinAsiento(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT v.transaccion_id AS TransaccionId,
                   v.comprobante AS Comprobante,
                   v.fecha_contable AS FechaContable,
                   v.valor AS ValorCentavos,
                   v.asiento_id AS AsientoId,
                   a.estado AS EstadoAsiento,
                   a.total_debe AS TotalDebeAsientoCentavos
            FROM v_tes_no_contabilizadas v
            LEFT JOIN con_asiento_contable a ON a.asiento_id = v.asiento_id
            WHERE v.fecha_contable <= @fechaCorte
            ORDER BY v.fecha_contable ASC, v.comprobante ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaTransaccionSinAsiento>(
            new CommandDefinition(sql, new { fechaCorte }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new TransaccionSinAsiento(
                f.TransaccionId,
                f.Comprobante,
                f.FechaContable,
                Dinero.DeCentavos(f.ValorCentavos),
                f.AsientoId,
                f.EstadoAsiento,
                f.TotalDebeAsientoCentavos is { } totalDebe ? Dinero.DeCentavos(totalDebe) : null))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DiscrepanciaSaldoAhorro>> ListarDiscrepanciasAhorro(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT cuenta_ahorro_id AS CuentaAhorroId,
                   version_producto_id AS VersionProductoId,
                   saldo_guardado AS SaldoGuardadoCentavos,
                   saldo_movimientos AS SaldoMovimientosCentavos
            FROM v_aho_conciliacion_saldos
            ORDER BY cuenta_ahorro_id ASC, version_producto_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaDiscrepanciaAhorro>(
            new CommandDefinition(sql, transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new DiscrepanciaSaldoAhorro(
                f.CuentaAhorroId,
                f.VersionProductoId,
                Dinero.DeCentavos(f.SaldoGuardadoCentavos),
                Dinero.DeCentavos(f.SaldoMovimientosCentavos)))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<int> ContarDiscrepanciasPatrimonialesYFondos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT
                (SELECT COUNT(*) FROM v_apo_conciliacion_saldos)
              + (SELECT COUNT(*) FROM v_fon_conciliacion_saldos)
              + (SELECT COUNT(*)
                 FROM apo_cuenta_aportacion c
                 WHERE c.certificados_emitidos <> (
                     SELECT COUNT(*)
                     FROM apo_certificado_aportacion cert
                     WHERE cert.cuenta_aportacion_id = c.cuenta_aportacion_id
                       AND cert.estado = 'VIGENTE'
                 ));
            """;

        var total = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return checked((int)total);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PartidaAuxiliarContable>> ConsultarPartidasAuxiliaresContraMayor(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        Guid? periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var periodoTexto = fechaCorte.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var usaSaldoMaterializado = periodoContableId is { } pid &&
            await ExistenSaldosMaterializadosAsync(transaccion, pid, ct).ConfigureAwait(false);

        var fuenteMayor = usaSaldoMaterializado
            ? FuenteSaldoContable
            : periodoContableId.HasValue
                ? FuenteVistaCorte
                : FuenteMovimientoCuenta;

        var saldoAhorros = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM aho_corte_cuenta_ahorro WHERE fecha_corte = @fechaCorte) THEN
                    (SELECT COALESCE(SUM(saldo_final), 0)
                     FROM aho_corte_cuenta_ahorro
                     WHERE fecha_corte = @fechaCorte)
                WHEN EXISTS (SELECT 1 FROM aho_movimiento_ahorro WHERE fecha_valor > @fechaCorte) THEN
                    (SELECT COALESCE(SUM(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END), 0)
                     FROM aho_movimiento_ahorro m
                     JOIN aho_cuenta_ahorro c ON c.cuenta_ahorro_id = m.cuenta_ahorro_id
                     WHERE c.estado <> 'CANCELADA'
                       AND m.fecha_valor <= @fechaCorte)
                ELSE
                (SELECT COALESCE(SUM(c.saldo_contable), 0)
                 FROM aho_cuenta_ahorro c
                     WHERE c.estado <> 'CANCELADA')
            END;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var saldoCartera = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM cre_corte_credito WHERE fecha_corte = @fechaCorte) THEN
                    (SELECT COALESCE(SUM(saldo_total), 0)
                     FROM cre_corte_credito
                     WHERE fecha_corte = @fechaCorte)
                ELSE
                    (SELECT COALESCE(SUM(saldo_capital), 0)
                     FROM cre_credito
                     WHERE estado = 'VIGENTE'
                       AND COALESCE(fecha_desembolso, fecha_concesion) <= @fechaCorte)
            END;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var saldoCaja = await ConsultarEscalarLongAsync(
            transaccion,
            """
            WITH ultimos AS (
                SELECT caja_id,
                       saldo_sistema,
                       ROW_NUMBER() OVER (PARTITION BY caja_id ORDER BY fecha DESC, turno_id DESC) AS rn
                FROM tes_turno_caja
                WHERE fecha <= @fechaCorte
            )
            SELECT COALESCE(SUM(saldo_sistema), 0)
            FROM ultimos
            WHERE rn = 1;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var saldoInversiones = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT COALESCE(SUM(monto), 0)
            FROM tes_inversion
            WHERE estado IN ('VIGENTE', 'VENCIDA', 'RENOVADA')
              AND apertura <= @fechaCorte;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var saldoActivosFijos = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT COALESCE(SUM(costo), 0)
            FROM tes_activo_fijo
            WHERE estado IN ('ACTIVO', 'DEPRECIADO')
              AND fecha_compra <= @fechaCorte;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var saldoDepreciacion = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT COALESCE(SUM(d.valor), 0)
            FROM tes_depreciacion d
            JOIN tes_activo_fijo a ON a.activo_id = d.activo_id
            WHERE a.estado IN ('ACTIVO', 'DEPRECIADO')
              AND d.periodo <= @periodoTexto;
            """,
            new { periodoTexto },
            ct).ConfigureAwait(false);

        var saldoFinanciamientos = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT COALESCE(SUM(saldo), 0)
            FROM tes_financiamiento
            WHERE estado = 'VIGENTE'
              AND fecha_concesion <= @fechaCorte;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var saldoBancos = await ConsultarEscalarLongAsync(
            transaccion,
            """
            SELECT COALESCE(SUM(
                CASE
                    WHEN tipo IN ('TRANSFERENCIA_ENTRANTE', 'DEPOSITO', 'NOTA_CREDITO') THEN valor
                    ELSE -valor
                END), 0)
            FROM tes_movimiento_bancario
            WHERE fecha <= @fechaCorte;
            """,
            new { fechaCorte },
            ct).ConfigureAwait(false);

        var mayorAhorros = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "2101", null, ct).ConfigureAwait(false);
        var mayorCartera = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "14", "1499", ct).ConfigureAwait(false);
        var mayorCaja = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "1101", null, ct).ConfigureAwait(false);
        var mayorBancos = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "1103", null, ct).ConfigureAwait(false);
        var mayorInversiones = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "13", null, ct).ConfigureAwait(false);
        var mayorActivosFijos = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "18", "1899", ct).ConfigureAwait(false);
        var mayorDepreciacion = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "1899", null, ct).ConfigureAwait(false);
        var mayorFinanciamientos = await ConsultarSaldoMayorAsync(transaccion, fechaCorte, periodoContableId, usaSaldoMaterializado, "26", null, ct).ConfigureAwait(false);

        return
        [
            new PartidaAuxiliarContable("AHORROS", "2101", "Depósitos a la vista (ahorros)", Dinero.DeCentavos(saldoAhorros), Dinero.DeCentavos(mayorAhorros), fuenteMayor),
            new PartidaAuxiliarContable("CARTERA", "14", "Cartera de créditos (capital)", Dinero.DeCentavos(saldoCartera), Dinero.DeCentavos(mayorCartera), fuenteMayor),
            new PartidaAuxiliarContable("CAJA", "1101", "Caja y turnos", Dinero.DeCentavos(saldoCaja), Dinero.DeCentavos(mayorCaja), fuenteMayor),
            new PartidaAuxiliarContable("BANCOS", "1103", "Bancos e instituciones financieras", Dinero.DeCentavos(saldoBancos), Dinero.DeCentavos(mayorBancos), fuenteMayor),
            new PartidaAuxiliarContable("INVERSIONES", "13", "Inversiones", Dinero.DeCentavos(saldoInversiones), Dinero.DeCentavos(mayorInversiones), fuenteMayor),
            new PartidaAuxiliarContable("ACTIVOS_FIJOS", "18", "Propiedades y equipo (costo)", Dinero.DeCentavos(saldoActivosFijos), Dinero.DeCentavos(mayorActivosFijos), fuenteMayor),
            new PartidaAuxiliarContable("DEPRECIACION_ACUMULADA", "1899", "Depreciación acumulada", Dinero.DeCentavos(saldoDepreciacion), Dinero.DeCentavos(mayorDepreciacion), fuenteMayor),
            new PartidaAuxiliarContable("FINANCIAMIENTOS", "26", "Obligaciones financieras", Dinero.DeCentavos(saldoFinanciamientos), Dinero.DeCentavos(mayorFinanciamientos), fuenteMayor),
        ];
    }

    private static async Task<bool> ExistenSaldosMaterializadosAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM con_saldo_contable
                WHERE periodo_contable_id = @periodoContableId
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { periodoContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) != 0L;
    }

    private static Task<long> ConsultarSaldoMayorAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        Guid? periodoContableId,
        bool usaSaldoMaterializado,
        string prefijoIncluir,
        string? prefijoExcluir,
        CancellationToken ct)
    {
        if (usaSaldoMaterializado && periodoContableId is { } pidMaterializado)
        {
            const string sqlMaterializado = """
                SELECT COALESCE(SUM(sc.saldo_final), 0)
                FROM con_saldo_contable sc
                JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = sc.cuenta_contable_id
                WHERE sc.periodo_contable_id = @periodoContableId
                  AND pc.movimiento = 1
                  AND EXISTS (
                      SELECT 1
                      FROM v_con_cuenta_ancestro h
                      WHERE h.cuenta_contable_id = sc.cuenta_contable_id
                        AND h.codigo_cuc_ancestro = @prefijoIncluir
                  )
                  AND (@prefijoExcluir IS NULL OR NOT EXISTS (
                      SELECT 1
                      FROM v_con_cuenta_ancestro hx
                      WHERE hx.cuenta_contable_id = sc.cuenta_contable_id
                        AND hx.codigo_cuc_ancestro = @prefijoExcluir
                  ));
                """;

            return ConsultarEscalarLongAsync(
                transaccion,
                sqlMaterializado,
                new { periodoContableId = pidMaterializado, prefijoIncluir, prefijoExcluir },
                ct);
        }

        if (periodoContableId is { } pidCorte)
        {
            const string sqlVistaCorte = """
                SELECT COALESCE(SUM(s.saldo), 0)
                FROM v_con_saldo_cuenta_corte s
                JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = s.cuenta_contable_id
                WHERE s.periodo_contable_id = @periodoContableId
                  AND pc.movimiento = 1
                  AND EXISTS (
                      SELECT 1
                      FROM v_con_cuenta_ancestro h
                      WHERE h.cuenta_contable_id = s.cuenta_contable_id
                        AND h.codigo_cuc_ancestro = @prefijoIncluir
                  )
                  AND (@prefijoExcluir IS NULL OR NOT EXISTS (
                      SELECT 1
                      FROM v_con_cuenta_ancestro hx
                      WHERE hx.cuenta_contable_id = s.cuenta_contable_id
                        AND hx.codigo_cuc_ancestro = @prefijoExcluir
                  ));
                """;

            return ConsultarEscalarLongAsync(
                transaccion,
                sqlVistaCorte,
                new { periodoContableId = pidCorte, prefijoIncluir, prefijoExcluir },
                ct);
        }

        const string sqlMovimiento = """
            SELECT COALESCE(SUM(m.efecto), 0)
            FROM v_con_movimiento_cuenta m
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = m.cuenta_contable_id
            WHERE m.fecha <= @fechaCorte
              AND pc.movimiento = 1
              AND EXISTS (
                  SELECT 1
                  FROM v_con_cuenta_ancestro h
                  WHERE h.cuenta_contable_id = m.cuenta_contable_id
                    AND h.codigo_cuc_ancestro = @prefijoIncluir
              )
              AND (@prefijoExcluir IS NULL OR NOT EXISTS (
                  SELECT 1
                  FROM v_con_cuenta_ancestro hx
                  WHERE hx.cuenta_contable_id = m.cuenta_contable_id
                    AND hx.codigo_cuc_ancestro = @prefijoExcluir
              ));
            """;

        return ConsultarEscalarLongAsync(
            transaccion,
            sqlMovimiento,
            new { fechaCorte, prefijoIncluir, prefijoExcluir },
            ct);
    }

    private static Task<long> ConsultarEscalarLongAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        object? parametros,
        CancellationToken ct) =>
        transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct));

    private sealed class FilaPeriodo
    {
        public Guid PeriodoContableId { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaTransaccionSinAsiento
    {
        public Guid TransaccionId { get; init; }
        public string Comprobante { get; init; } = string.Empty;
        public DateOnly FechaContable { get; init; }
        public long ValorCentavos { get; init; }
        public Guid? AsientoId { get; init; }
        public string? EstadoAsiento { get; init; }
        public long? TotalDebeAsientoCentavos { get; init; }
    }

    private sealed class FilaDiscrepanciaAhorro
    {
        public Guid CuentaAhorroId { get; init; }
        public Guid VersionProductoId { get; init; }
        public long SaldoGuardadoCentavos { get; init; }
        public long SaldoMovimientosCentavos { get; init; }
    }
}
