using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;

/// <summary>Repositorio SQL directo con Dapper para devengo diario, capitalización de intereses y generación de mora con débito automático.</summary>
public sealed class ProcesosFinancierosRepositorio : IProcesosFinancierosRepositorio
{
    public ProcesosFinancierosRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<CuentaActivaParaDevengo>> ListarCuentasActivasConTasaVigente(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT c.cuenta_ahorro_id AS CuentaAhorroId,
                   c.socio_id AS SocioId,
                   c.saldo_contable AS SaldoContableCentavos,
                   COALESCE(
                       (SELECT t.tasa_nominal_anual
                        FROM aho_tasa_ahorro t
                        JOIN aho_contrato_ahorro ct ON ct.version_producto_id = t.version_producto_id
                        WHERE ct.cuenta_ahorro_id = c.cuenta_ahorro_id
                          AND t.vigente_desde <= @fecha
                          AND (t.vigente_hasta IS NULL OR t.vigente_hasta >= @fecha)
                        ORDER BY t.vigente_desde DESC, t.tasa_id DESC
                        LIMIT 1),
                       0
                   ) AS TasaNominalAnualMillonesimas,
                   c.interes_acumulado AS InteresAcumuladoActualCentavos,
                   COALESCE(
                       (SELECT SUM(d.interes)
                        FROM aho_interes_ahorro_diario d
                        WHERE d.cuenta_ahorro_id = c.cuenta_ahorro_id
                          AND d.capitalizacion_id IS NULL),
                       0
                   ) AS DevengosNoCapitalizadosMillonesimas
            FROM aho_cuenta_ahorro c
            WHERE c.estado = 'ACTIVA'
              AND c.saldo_contable > 0
            ORDER BY c.cuenta_ahorro_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCuentaDevengo>(
            new CommandDefinition(sql, new { fecha }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return
        [
            .. filas.Select(static f => new CuentaActivaParaDevengo(
                f.CuentaAhorroId,
                f.SocioId,
                f.SaldoContableCentavos,
                f.TasaNominalAnualMillonesimas,
                f.InteresAcumuladoActualCentavos,
                f.DevengosNoCapitalizadosMillonesimas)),
        ];
    }

    private sealed class FilaCuentaDevengo
    {
        public Guid CuentaAhorroId { get; set; }
        public Guid SocioId { get; set; }
        public long SaldoContableCentavos { get; set; }
        public long TasaNominalAnualMillonesimas { get; set; }
        public long InteresAcumuladoActualCentavos { get; set; }
        public long DevengosNoCapitalizadosMillonesimas { get; set; }
    }

    /// <inheritdoc />
    public async Task<bool> ExisteDevengoDiario(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT COUNT(*) FROM aho_interes_ahorro_diario
            WHERE cuenta_ahorro_id = @cuentaAhorroId AND fecha = @fecha;
            """;
        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { cuentaAhorroId, fecha }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public Task InsertarDevengoDiario(
        ITransaccionUnidadDeTrabajo tx,
        DevengoDiarioEntrada entrada,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(entrada);
        const string sql = """
            INSERT INTO aho_interes_ahorro_diario (
                devengo_id, cuenta_ahorro_id, fecha, saldo_base, tasa, base_dias, interes
            ) VALUES (
                @DevengoId, @CuentaAhorroId, @Fecha, @SaldoBaseCentavos, @TasaMillonesimas, @BaseDias, @InteresMillonesimasCentavo
            );
            """;
        return tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, entrada, tx.Transaccion, cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarInteresAcumuladoCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        long interesAcumuladoCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            UPDATE aho_cuenta_ahorro
            SET interes_acumulado = @interesAcumuladoCentavos
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;
        return tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { cuentaAhorroId, interesAcumuladoCentavos }, tx.Transaccion, cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<(Guid? CuentaGastoInteres410115Id, Guid? CuentaPasivoInteres250105Id)> ObtenerCuentasContablesDevengoAhorro(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT
                (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '410115' AND movimiento = 1 LIMIT 1) AS CuentaGasto,
                (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '250105' AND movimiento = 1 LIMIT 1) AS CuentaPasivo;
            """;
        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCuentasDevengo>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return (fila?.CuentaGasto, fila?.CuentaPasivo);
    }

    private sealed record FilaCuentasDevengo(Guid? CuentaGasto, Guid? CuentaPasivo);

    /// <inheritdoc />
    public async Task<IReadOnlyList<CuentaPendienteCapitalizacion>> ListarCuentasConDevengosPendientes(
        ITransaccionUnidadDeTrabajo tx,
        string periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sqlCuentas = """
            SELECT DISTINCT c.cuenta_ahorro_id AS CuentaAhorroId,
                   c.socio_id AS SocioId,
                   c.saldo_contable AS SaldoContableCentavos,
                   sc.version_producto_id AS VersionProductoId,
                   COALESCE((SELECT MAX(m.secuencia_movimiento) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id), 0) AS UltimaSecuenciaMovimiento,
                   comp.producto_id AS ProductoId
            FROM aho_cuenta_ahorro c
            JOIN aho_contrato_ahorro sc ON sc.cuenta_ahorro_id = c.cuenta_ahorro_id
            JOIN aho_version_producto comp ON comp.version_producto_id = sc.version_producto_id
            JOIN aho_interes_ahorro_diario d ON d.cuenta_ahorro_id = c.cuenta_ahorro_id
            WHERE c.estado IN ('ACTIVA', 'INACTIVA')
              AND d.capitalizacion_id IS NULL
              AND substr(d.fecha, 1, 7) = @periodo
            ORDER BY c.cuenta_ahorro_id ASC;
            """;

        var cuentas = (await tx.Conexion.QueryAsync<FilaCuentaCap>(
            new CommandDefinition(sqlCuentas, new { periodo }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        var resultado = new List<CuentaPendienteCapitalizacion>(cuentas.Length);
        const string sqlDevengos = """
            SELECT interes
            FROM aho_interes_ahorro_diario
            WHERE cuenta_ahorro_id = @cuentaAhorroId
              AND capitalizacion_id IS NULL
              AND substr(fecha, 1, 7) = @periodo
            ORDER BY fecha ASC;
            """;

        foreach (var c in cuentas)
        {
            if (c.VersionProductoId == Guid.Empty)
            {
                continue;
            }

            var devengos = (await tx.Conexion.QueryAsync<long>(
                new CommandDefinition(sqlDevengos, new { cuentaAhorroId = c.CuentaAhorroId, periodo }, tx.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false)).ToArray();

            resultado.Add(new CuentaPendienteCapitalizacion(
                c.CuentaAhorroId,
                c.SocioId,
                c.SaldoContableCentavos,
                c.VersionProductoId,
                c.UltimaSecuenciaMovimiento,
                devengos,
                c.ProductoId));
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteCapitalizacionPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        string periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT COUNT(*) FROM aho_capitalizacion_ahorro
            WHERE cuenta_ahorro_id = @cuentaAhorroId AND periodo = @periodo;
            """;
        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { cuentaAhorroId, periodo }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) > 0;
    }

    /// <inheritdoc />
    public async Task RegistrarCapitalizacionYMovimiento(
        ITransaccionUnidadDeTrabajo tx,
        Guid capitalizacionId,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        Guid transaccionId,
        Guid movimientoId,
        string periodo,
        DateOnly fechaValor,
        long interesCentavos,
        long saldoResultante,
        int nuevaSecuencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (
                @movimientoId, @transaccionId, @cuentaAhorroId, @versionProductoId,
                'C', @interesCentavos, @saldoResultante, @fechaValor, @nuevaSecuencia
            );

            UPDATE aho_cuenta_ahorro
            SET saldo_contable = saldo_contable + @interesCentavos,
                interes_acumulado = 0
            WHERE cuenta_ahorro_id = @cuentaAhorroId;

            INSERT INTO aho_capitalizacion_ahorro (
                capitalizacion_id, cuenta_ahorro_id, periodo, interes_total, movimiento_id
            ) VALUES (
                @capitalizacionId, @cuentaAhorroId, @periodo, @interesCentavos, @movimientoId
            );

            UPDATE aho_interes_ahorro_diario
            SET capitalizacion_id = @capitalizacionId
            WHERE cuenta_ahorro_id = @cuentaAhorroId
              AND capitalizacion_id IS NULL
              AND substr(fecha, 1, 7) = @periodo;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    capitalizacionId,
                    cuentaAhorroId,
                    versionProductoId,
                    transaccionId,
                    movimientoId,
                    periodo,
                    fechaValor,
                    interesCentavos,
                    saldoResultante,
                    nuevaSecuencia,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CuotaParaMora>> ListarCuotasVencidasParaMora(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT q.cuota_id AS CuotaId,
                   q.credito_id AS CreditoId,
                   c.socio_id AS SocioId,
                   q.numero AS Numero,
                   q.vencimiento AS Vencimiento,
                   q.capital AS CapitalCentavos,
                   q.interes AS InteresCentavos,
                   q.capital_pagado AS CapitalPagadoCentavos,
                   q.interes_pagado AS InteresPagadoCentavos,
                   q.estado AS EstadoCuota,
                   c.tasa_nominal_anual AS TasaNominalAnualMillonesimas,
                   COALESCE((SELECT SUM(cg.valor) FROM cre_cargo_credito cg WHERE cg.cuota_id = q.cuota_id AND cg.tipo = 'MORA'), 0) AS MoraYaRegistradaCentavos,
                   COALESCE((SELECT SUM(cg.pagado) FROM cre_cargo_credito cg WHERE cg.cuota_id = q.cuota_id AND cg.tipo = 'MORA'), 0) AS MoraPagadaCentavos,
                   COALESCE((SELECT SUM(cg.condonado) FROM cre_cargo_credito cg WHERE cg.cuota_id = q.cuota_id AND cg.tipo = 'MORA'), 0) AS MoraCondonadaCentavos,
                   c.producto_id AS ProductoId,
                   pr.segmento_id AS SegmentoId,
                   c.estado_cartera AS EstadoCartera
            FROM cre_cuota_credito q
            JOIN cre_credito c ON c.credito_id = q.credito_id
            JOIN cre_producto_credito pr ON pr.producto_id = c.producto_id
            WHERE c.estado = 'VIGENTE'
              AND q.estado IN ('PENDIENTE', 'PARCIAL', 'VENCIDA')
              AND q.vencimiento < @fechaCorte
              AND (q.capital - q.capital_pagado) > 0
            ORDER BY q.credito_id ASC, q.numero ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCuotaParaMora>(
            new CommandDefinition(sql, new { fechaCorte }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return filas.Select(f => new CuotaParaMora(
            f.CuotaId,
            f.CreditoId,
            f.SocioId,
            f.Numero,
            f.Vencimiento,
            f.CapitalCentavos,
            f.InteresCentavos,
            f.CapitalPagadoCentavos,
            f.InteresPagadoCentavos,
            f.EstadoCuota,
            f.TasaNominalAnualMillonesimas,
            f.MoraYaRegistradaCentavos,
            f.MoraPagadaCentavos,
            f.MoraCondonadaCentavos,
            f.ProductoId,
            f.SegmentoId,
            f.EstadoCartera)).ToArray();
    }

    /// <inheritdoc />
    public async Task MarcarCuotaVencidaYRegistrarMora(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        long baseCapitalVencidoCentavos,
        long moraAcumuladaCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                "UPDATE cre_cuota_credito SET estado = 'VENCIDA' WHERE cuota_id = @cuotaId AND estado IN ('PENDIENTE', 'PARCIAL');",
                new { cuotaId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (moraAcumuladaCentavos <= 0)
        {
            return;
        }

        // cre_cargo_credito es de solo inserción por trigger regulatorio: se registra el delta incremental diario.
        var moraYaRegistrada = await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                "SELECT COALESCE(SUM(valor), 0) FROM cre_cargo_credito WHERE cuota_id = @cuotaId AND tipo = 'MORA';",
                new { cuotaId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var deltaMora = moraAcumuladaCentavos - moraYaRegistrada;
        if (deltaMora <= 0)
        {
            return;
        }

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO cre_cargo_credito (
                    cargo_id, cuota_id, tipo, base_capital_vencido, valor, pagado, condonado
                ) VALUES (
                    @cargoId, @cuotaId, 'MORA', @baseCapitalVencidoCentavos, @deltaMora, 0, 0
                );
                """,
                new
                {
                    cargoId = Guid.CreateVersion7(),
                    cuotaId,
                    baseCapitalVencidoCentavos,
                    deltaMora,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarEstadoMoraCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            UPDATE cre_credito
            SET capital_vencido = COALESCE((
                    SELECT SUM(capital - capital_pagado)
                    FROM cre_cuota_credito
                    WHERE credito_id = @creditoId AND estado = 'VENCIDA'
                ), 0),
                saldo_capital = COALESCE((
                    SELECT SUM(capital - capital_pagado)
                    FROM cre_cuota_credito
                    WHERE credito_id = @creditoId AND estado <> 'PAGADA'
                ), 0),
                dias_mora = COALESCE((
                    SELECT MAX(CAST(julianday(@fechaCorte) - julianday(vencimiento) AS INTEGER))
                    FROM cre_cuota_credito
                    WHERE credito_id = @creditoId AND estado = 'VENCIDA'
                ), 0),
                estado_cartera = CASE
                    WHEN EXISTS (SELECT 1 FROM cre_cuota_credito WHERE credito_id = @creditoId AND estado = 'VENCIDA')
                        THEN 'NO_DEVENGA'
                    ELSE 'POR_VENCER'
                END,
                estado = CASE
                    WHEN NOT EXISTS (SELECT 1 FROM cre_cuota_credito WHERE credito_id = @creditoId AND estado <> 'PAGADA')
                        THEN 'CANCELADO'
                    ELSE estado
                END
            WHERE credito_id = @creditoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { creditoId, fechaCorte }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<CuentaAhorroParaDebito?> ObtenerCuentaAhorroParaDebito(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT c.cuenta_ahorro_id AS CuentaAhorroId,
                   c.socio_id AS SocioId,
                   c.saldo_contable AS SaldoContableCentavos,
                   MAX(
                       c.saldo_bloqueado,
                       COALESCE((
                           SELECT SUM(b.valor)
                           FROM aho_bloqueo_ahorro b
                           WHERE b.cuenta_ahorro_id = c.cuenta_ahorro_id
                             AND b.estado = 'VIGENTE'
                       ), 0)
                   ) AS SaldoBloqueadoCentavos,
                   sc.version_producto_id AS VersionProductoId,
                   COALESCE((SELECT MAX(m.secuencia_movimiento) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id), 0) AS UltimaSecuenciaMovimiento,
                   comp.saldo_minimo AS SaldoMinimoCentavos
            FROM aho_cuenta_ahorro c
            JOIN aho_contrato_ahorro sc ON sc.cuenta_ahorro_id = c.cuenta_ahorro_id
            JOIN aho_version_producto comp ON comp.version_producto_id = sc.version_producto_id
            WHERE c.socio_id = @socioId
              AND c.estado = 'ACTIVA'
              AND comp.retirable = 1
            LIMIT 1;
            """;
        var f = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCuentaParaDebito>(
            new CommandDefinition(sql, new { socioId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return f is null
            ? null
            : new CuentaAhorroParaDebito(
                f.CuentaAhorroId,
                f.SocioId,
                f.SaldoContableCentavos,
                f.SaldoBloqueadoCentavos,
                f.VersionProductoId,
                f.UltimaSecuenciaMovimiento,
                f.SaldoMinimoCentavos);
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerCanalDebitoCuentaId(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = "SELECT canal_id FROM cre_canal_pago WHERE codigo = 'DEBITO_CUENTA' LIMIT 1;";
        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(tx, sql, ct: ct);
    }

    /// <inheritdoc />
    public async Task RegistrarDebitoAutomaticoCuota(
        ITransaccionUnidadDeTrabajo tx,
        PagoCredito pago,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        DateOnly fechaCorte,
        long saldoResultante,
        int nuevaSecuencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (
                @movimientoId, @transaccionId, @cuentaAhorroId, @versionProductoId,
                'D', @montoTotalCentavos, @saldoResultante, @fechaCorte, @nuevaSecuencia
            );

            UPDATE aho_cuenta_ahorro
            SET saldo_contable = saldo_contable - @montoTotalCentavos,
                fecha_ultimo_movimiento = @fechaCorte
            WHERE cuenta_ahorro_id = @cuentaAhorroId;


            UPDATE cre_cuota_credito
            SET capital_pagado = capital,
                interes_pagado = interes,
                estado = 'PAGADA'
            WHERE cuota_id = @cuotaId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    movimientoId = Guid.CreateVersion7(),
                    transaccionId = pago.TransaccionId,
                    cuentaAhorroId,
                    versionProductoId,
                    montoTotalCentavos = pago.Valor.Centavos,
                    saldoResultante,
                    fechaCorte,
                    nuevaSecuencia,
                    cuotaId = pago.Detalles[0].CuotaId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        foreach (var detalle in pago.Detalles.Where(static d => d.CargoId.HasValue))
        {
            var filas = await tx.Conexion.ExecuteAsync(new CommandDefinition(
                """
                UPDATE cre_cargo_credito
                SET pagado = pagado + @abono
                WHERE cargo_id = @cargoId AND cuota_id = @cuotaId
                  AND valor - pagado - condonado = @abono;
                """,
                new { cargoId = detalle.CargoId, cuotaId = detalle.CuotaId, abono = detalle.Valor.Centavos },
                tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
            if (filas != 1)
            {
                throw new InvalidOperationException("El saldo del cargo de mora cambió antes de aplicar el débito.");
            }
        }
    }

    private sealed class FilaCuentaCap
    {
        public Guid CuentaAhorroId { get; init; }
        public Guid SocioId { get; init; }
        public long SaldoContableCentavos { get; init; }
        public Guid VersionProductoId { get; init; }
        public int UltimaSecuenciaMovimiento { get; init; }
        public Guid? ProductoId { get; init; }
    }

    private sealed class FilaCuotaParaMora
    {
        public Guid CuotaId { get; init; }
        public Guid CreditoId { get; init; }
        public Guid SocioId { get; init; }
        public int Numero { get; init; }
        public DateOnly Vencimiento { get; init; }
        public long CapitalCentavos { get; init; }
        public long InteresCentavos { get; init; }
        public long CapitalPagadoCentavos { get; init; }
        public long InteresPagadoCentavos { get; init; }
        public string EstadoCuota { get; init; } = string.Empty;
        public long TasaNominalAnualMillonesimas { get; init; }
        public long MoraYaRegistradaCentavos { get; init; }
        public long MoraPagadaCentavos { get; init; }
        public long MoraCondonadaCentavos { get; init; }
        public Guid ProductoId { get; init; }
        public Guid SegmentoId { get; init; }
        public string EstadoCartera { get; init; } = string.Empty;
    }

    private sealed class FilaCuentaParaDebito
    {
        public Guid CuentaAhorroId { get; init; }
        public Guid SocioId { get; init; }
        public long SaldoContableCentavos { get; init; }
        public long SaldoBloqueadoCentavos { get; init; }
        public Guid VersionProductoId { get; init; }
        public int UltimaSecuenciaMovimiento { get; init; }
        public long SaldoMinimoCentavos { get; init; }
    }
}
