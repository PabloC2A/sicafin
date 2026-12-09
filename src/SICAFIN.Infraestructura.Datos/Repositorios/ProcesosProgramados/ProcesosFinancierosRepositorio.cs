using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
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
                        JOIN aho_componente_ahorro comp ON comp.componente_id = t.componente_id
                        WHERE comp.activo = 1
                          AND comp.codigo <> 'FONDO_SOLIDARIO'
                          AND t.vigente_desde <= @fecha
                          AND (t.vigente_hasta IS NULL OR t.vigente_hasta >= @fecha)
                        ORDER BY t.vigente_desde DESC, t.tasa_id DESC
                        LIMIT 1),
                       0
                   ) AS TasaNominalAnualMillonesimas
            FROM aho_cuenta_ahorro c
            WHERE c.estado = 'ACTIVA'
              AND c.saldo_contable > 0
            ORDER BY c.cuenta_ahorro_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<CuentaActivaParaDevengo>(
            new CommandDefinition(sql, new { fecha }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return filas.ToArray();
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
                   COALESCE(
                       (SELECT sc.componente_id FROM aho_saldo_componente sc
                        JOIN aho_componente_ahorro comp ON comp.componente_id = sc.componente_id
                        WHERE sc.cuenta_ahorro_id = c.cuenta_ahorro_id AND comp.activo = 1
                        ORDER BY comp.retirable DESC, sc.componente_id ASC LIMIT 1),
                       (SELECT comp.componente_id FROM aho_componente_ahorro comp
                        WHERE comp.activo = 1 AND comp.codigo <> 'FONDO_SOLIDARIO'
                        ORDER BY comp.retirable DESC, comp.componente_id ASC LIMIT 1)
                   ) AS ComponenteAhorroId,
                   COALESCE(
                       (SELECT sc.saldo FROM aho_saldo_componente sc
                        JOIN aho_componente_ahorro comp ON comp.componente_id = sc.componente_id
                        WHERE sc.cuenta_ahorro_id = c.cuenta_ahorro_id AND comp.activo = 1
                        ORDER BY comp.retirable DESC, sc.componente_id ASC LIMIT 1),
                       0
                   ) AS SaldoComponenteCentavos,
                   COALESCE((SELECT MAX(m.secuencia_movimiento) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id), 0) AS UltimaSecuenciaMovimiento,
                   COALESCE(
                       (SELECT comp.producto_id FROM aho_saldo_componente sc
                        JOIN aho_componente_ahorro comp ON comp.componente_id = sc.componente_id
                        WHERE sc.cuenta_ahorro_id = c.cuenta_ahorro_id AND comp.activo = 1
                        ORDER BY comp.retirable DESC, sc.componente_id ASC LIMIT 1),
                       (SELECT comp.producto_id FROM aho_componente_ahorro comp
                        WHERE comp.activo = 1 AND comp.codigo <> 'FONDO_SOLIDARIO'
                        ORDER BY comp.retirable DESC, comp.componente_id ASC LIMIT 1)
                   ) AS ProductoId
            FROM aho_cuenta_ahorro c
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
            if (c.ComponenteAhorroId == Guid.Empty)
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
                c.ComponenteAhorroId,
                c.SaldoComponenteCentavos,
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
        Guid componenteId,
        Guid transaccionId,
        Guid movimientoId,
        string periodo,
        DateOnly fechaValor,
        long interesCentavos,
        long saldoComponenteResultante,
        int nuevaSecuencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (
                @movimientoId, @transaccionId, @cuentaAhorroId, @componenteId,
                'C', @interesCentavos, @saldoComponenteResultante, @fechaValor, @nuevaSecuencia
            );

            INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo)
            VALUES (@cuentaAhorroId, @componenteId, @saldoComponenteResultante)
            ON CONFLICT(cuenta_ahorro_id, componente_id) DO UPDATE SET saldo = excluded.saldo;

            UPDATE aho_cuenta_ahorro
            SET saldo_contable = saldo_contable + @interesCentavos,
                interes_acumulado = 0,
                fecha_ultimo_movimiento = @fechaValor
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
                    componenteId,
                    transaccionId,
                    movimientoId,
                    periodo,
                    fechaValor,
                    interesCentavos,
                    saldoComponenteResultante,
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
                   (SELECT cg.cargo_id FROM cre_cargo_credito cg WHERE cg.cuota_id = q.cuota_id AND cg.tipo = 'MORA' ORDER BY cg.cargo_id DESC LIMIT 1) AS CargoMoraExistenteId,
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
            f.CargoMoraExistenteId,
            f.ProductoId,
            f.SegmentoId,
            f.EstadoCartera)).ToArray();
    }

    /// <inheritdoc />
    public async Task MarcarCuotaVencidaYRegistrarMora(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        Guid? cargoMoraExistenteId,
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
                   sc.componente_id AS ComponenteId,
                   sc.saldo AS SaldoComponenteCentavos,
                   COALESCE((SELECT MAX(m.secuencia_movimiento) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id), 0) AS UltimaSecuenciaMovimiento,
                   comp.saldo_minimo AS SaldoMinimoCentavos
            FROM aho_cuenta_ahorro c
            JOIN aho_saldo_componente sc ON sc.cuenta_ahorro_id = c.cuenta_ahorro_id
            JOIN aho_componente_ahorro comp ON comp.componente_id = sc.componente_id
            WHERE c.socio_id = @socioId
              AND c.estado = 'ACTIVA'
              AND comp.activo = 1
              AND comp.retirable = 1
            ORDER BY sc.saldo DESC, sc.componente_id ASC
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
                f.ComponenteId,
                f.SaldoComponenteCentavos,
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
        Guid creditoId,
        Guid cuotaId,
        Guid? cargoMoraId,
        Guid cuentaAhorroId,
        Guid componenteId,
        Guid transaccionId,
        Guid movimientoId,
        Guid pagoId,
        Guid canalId,
        DateOnly fechaCorte,
        long montoTotalCentavos,
        long abonoMoraCentavos,
        long abonoInteresCentavos,
        long abonoCapitalCentavos,
        long saldoComponenteResultante,
        int nuevaSecuencia,
        bool cuotaQuedaPagada,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (
                @movimientoId, @transaccionId, @cuentaAhorroId, @componenteId,
                'D', @montoTotalCentavos, @saldoComponenteResultante, @fechaCorte, @nuevaSecuencia
            );

            UPDATE aho_saldo_componente
            SET saldo = @saldoComponenteResultante
            WHERE cuenta_ahorro_id = @cuentaAhorroId AND componente_id = @componenteId;

            UPDATE aho_cuenta_ahorro
            SET saldo_contable = saldo_contable - @montoTotalCentavos,
                fecha_ultimo_movimiento = @fechaCorte
            WHERE cuenta_ahorro_id = @cuentaAhorroId;

            INSERT INTO cre_pago_credito (pago_id, transaccion_id, credito_id, canal_id, valor)
            VALUES (@pagoId, @transaccionId, @creditoId, @canalId, @montoTotalCentavos);

            UPDATE cre_cuota_credito
            SET capital_pagado = capital_pagado + @abonoCapitalCentavos,
                interes_pagado = interes_pagado + @abonoInteresCentavos,
                estado = CASE WHEN @cuotaQuedaPagada = 1 THEN 'PAGADA' ELSE 'PARCIAL' END
            WHERE cuota_id = @cuotaId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    movimientoId,
                    transaccionId,
                    cuentaAhorroId,
                    componenteId,
                    montoTotalCentavos,
                    saldoComponenteResultante,
                    fechaCorte,
                    nuevaSecuencia,
                    pagoId,
                    creditoId,
                    canalId,
                    abonoCapitalCentavos,
                    abonoInteresCentavos,
                    cuotaQuedaPagada = cuotaQuedaPagada ? 1 : 0,
                    cuotaId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (cargoMoraId is { } cid && abonoMoraCentavos > 0)
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "UPDATE cre_cargo_credito SET pagado = pagado + @abonoMoraCentavos WHERE cargo_id = @cid;",
                    new { cid, abonoMoraCentavos },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private sealed class FilaCuentaCap
    {
        public Guid CuentaAhorroId { get; init; }
        public Guid SocioId { get; init; }
        public long SaldoContableCentavos { get; init; }
        public Guid ComponenteAhorroId { get; init; }
        public long SaldoComponenteCentavos { get; init; }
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
        public Guid? CargoMoraExistenteId { get; init; }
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
        public Guid ComponenteId { get; init; }
        public long SaldoComponenteCentavos { get; init; }
        public int UltimaSecuenciaMovimiento { get; init; }
        public long SaldoMinimoCentavos { get; init; }
    }
}
