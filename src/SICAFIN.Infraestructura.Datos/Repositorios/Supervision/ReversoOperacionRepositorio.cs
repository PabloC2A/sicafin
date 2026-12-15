using System.Globalization;
using System.Text.Json;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Supervision;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Supervision;

/// <summary>
/// Repositorio SQL directo con Dapper para compensación de reversos,
/// reverso de transacciones y anulación de desembolso.
/// </summary>
public sealed class ReversoOperacionRepositorio : IReversoOperacionRepositorio
{
    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ReversoOperacionRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<TransaccionParaReversoDatos?> ObtenerTransaccionParaReverso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT t.transaccion_id AS TransaccionId,
                   t.comprobante AS Comprobante,
                   t.turno_id AS TurnoId,
                   t.tipo_id AS TipoId,
                   tt.codigo AS CodigoTipo,
                   tt.modulo AS ModuloTipo,
                   tt.naturaleza AS NaturalezaTipo,
                   tt.afecta_efectivo AS AfectaEfectivo,
                   tt.permitida_norma AS PermitidaNorma,
                   tt.requiere_doble_firma AS RequiereDobleFirma,
                   tt.monto_doble_firma AS MontoDobleFirmaCentavos,
                   t.socio_id AS SocioId,
                   t.proveedor_id AS ProveedorId,
                   t.documento_soporte AS DocumentoSoporte,
                   t.fecha_contable AS FechaContable,
                   t.valor AS ValorCentavos,
                   t.estado AS Estado,
                   t.reversa_de_id AS ReversaDeId,
                   t.asiento_id AS AsientoId,
                   CASE WHEN EXISTS (
                       SELECT 1 FROM tes_transaccion r WHERE r.reversa_de_id = t.transaccion_id
                   ) THEN 1 ELSE 0 END AS TieneReversoRegistrado
            FROM tes_transaccion t
            JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
            WHERE t.transaccion_id = @transaccionId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaTransaccionReverso>(
            new CommandDefinition(sql, new { transaccionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new TransaccionParaReversoDatos(
                fila.TransaccionId,
                fila.Comprobante,
                fila.TurnoId,
                fila.TipoId,
                fila.CodigoTipo,
                fila.ModuloTipo,
                fila.NaturalezaTipo,
                fila.AfectaEfectivo != 0,
                fila.PermitidaNorma != 0,
                fila.RequiereDobleFirma != 0,
                fila.MontoDobleFirmaCentavos,
                fila.SocioId,
                fila.ProveedorId,
                fila.DocumentoSoporte,
                fila.FechaContable,
                fila.ValorCentavos,
                fila.Estado,
                fila.ReversaDeId,
                fila.AsientoId,
                fila.TieneReversoRegistrado != 0);
    }

    /// <inheritdoc />
    public async Task<TipoTransaccionDatos?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        const string sql = """
            SELECT tipo_id AS TipoId,
                   codigo AS Codigo,
                   modulo AS Modulo,
                   naturaleza AS Naturaleza,
                   afecta_efectivo AS AfectaEfectivo,
                   permitida_norma AS PermitidaNorma,
                   requiere_doble_firma AS RequiereDobleFirma,
                   monto_doble_firma AS MontoDobleFirma
            FROM tes_tipo_transaccion
            WHERE codigo = @codigo
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaTipoTransaccion>(
            new CommandDefinition(sql, new { codigo = codigo.Trim() }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new TipoTransaccionDatos(
                fila.TipoId,
                fila.Codigo,
                fila.Modulo,
                fila.Naturaleza,
                fila.AfectaEfectivo,
                fila.PermitidaNorma,
                fila.RequiereDobleFirma,
                fila.MontoDobleFirma);
    }

    /// <inheritdoc />
    public async Task InsertarTransaccionReverso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        string comprobante,
        Guid? turnoId,
        Guid tipoId,
        Guid? socioId,
        Guid? proveedorId,
        string? documentoSoporte,
        DateOnly fechaContable,
        DateTimeOffset fechaHoraRealUtc,
        long valorCentavos,
        Guid reversaDeId,
        string motivoReverso,
        Guid registradoPor,
        Guid? aprobadoPor,
        Guid asientoId,
        string hashRegistro,
        Guid? solicitudAprobacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por,
                asiento_id, hash_registro, solicitud_aprobacion_id
            ) VALUES (
                @transaccionId, @comprobante, @turnoId, @tipoId, @socioId, @proveedorId,
                @documentoSoporte, @fechaContable, @fechaHoraReal, @valor, 'V',
                @reversaDeId, @motivoReverso, @registradoPor, @aprobadoPor,
                @asientoId, @hashRegistro, @solicitudAprobacionId
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    transaccionId,
                    comprobante,
                    turnoId,
                    tipoId,
                    socioId,
                    proveedorId,
                    documentoSoporte,
                    fechaContable,
                    fechaHoraReal = fechaHoraRealUtc.ToUniversalTime(),
                    valor = valorCentavos,
                    reversaDeId,
                    motivoReverso,
                    registradoPor,
                    aprobadoPor,
                    asientoId,
                    hashRegistro,
                    solicitudAprobacionId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> MarcarTransaccionOriginalRevertida(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE tes_transaccion
            SET estado = 'R'
            WHERE transaccion_id = @transaccionOriginalId
              AND estado = 'V';
            """;

        var filas = await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { transaccionOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return filas == 1;
    }

    /// <inheritdoc />
    public async Task<bool> AjustarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo tx,
        Guid turnoId,
        long deltaCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE tes_turno_caja
            SET saldo_sistema = saldo_sistema + @deltaCentavos
            WHERE turno_id = @turnoId
              AND estado = 'ABIERTO'
              AND (saldo_sistema + @deltaCentavos) >= 0;
            """;

        var filas = await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { turnoId, deltaCentavos }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return filas == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MovimientoAhorroOriginalDatos>> ListarMovimientosAhorroDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT m.movimiento_id AS MovimientoId,
                   m.transaccion_id AS TransaccionId,
                   m.cuenta_ahorro_id AS CuentaAhorroId,
                   c.estado AS EstadoCuenta,
                   c.saldo_contable AS SaldoContableCuentaCentavos,
                   MAX(
                       c.saldo_bloqueado,
                       COALESCE((
                           SELECT SUM(b.valor)
                           FROM aho_bloqueo_ahorro b
                           WHERE b.cuenta_ahorro_id = c.cuenta_ahorro_id
                             AND b.estado = 'VIGENTE'
                       ), 0)
                   ) AS SaldoBloqueadoCuentaCentavos,
                   m.version_producto_id AS VersionProductoId,
                   m.naturaleza AS Naturaleza,
                   m.valor AS ValorCentavos,
                   m.saldo_resultante AS SaldoResultanteOriginalCentavos,
                   m.fecha_valor AS FechaValor,
                   m.secuencia_movimiento AS SecuenciaMovimiento,
                   comp.saldo_minimo AS SaldoMinimoContratoCentavos
            FROM aho_movimiento_ahorro m
            JOIN aho_cuenta_ahorro c ON c.cuenta_ahorro_id = m.cuenta_ahorro_id
            JOIN aho_version_producto comp ON comp.version_producto_id = m.version_producto_id
            WHERE m.transaccion_id = @transaccionOriginalId
            ORDER BY m.secuencia_movimiento ASC, m.movimiento_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaMovimientoAhorro>(
            new CommandDefinition(sql, new { transaccionOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return
        [
            .. filas.Select(static f => new MovimientoAhorroOriginalDatos(
                f.MovimientoId,
                f.TransaccionId,
                f.CuentaAhorroId,
                f.EstadoCuenta,
                f.SaldoContableCuentaCentavos,
                f.SaldoBloqueadoCuentaCentavos,
                f.VersionProductoId,
                f.Naturaleza,
                f.ValorCentavos,
                f.SaldoResultanteOriginalCentavos,
                f.FechaValor,
                f.SecuenciaMovimiento,
                f.SaldoMinimoContratoCentavos)),
        ];
    }

    /// <inheritdoc />
    public async Task<long> ObtenerSaldoActualCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT saldo_resultante
            FROM aho_movimiento_ahorro
            WHERE cuenta_ahorro_id = @cuentaAhorroId
              AND version_producto_id = @versionProductoId
            ORDER BY secuencia_movimiento DESC
            LIMIT 1;
            """;

        var saldo = await tx.Conexion.QuerySingleOrDefaultAsync<long?>(
            new CommandDefinition(sql, new { cuentaAhorroId, versionProductoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return saldo ?? 0L;
    }

    /// <inheritdoc />
    public async Task<long> ObtenerSiguienteSecuenciaMovimiento(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COALESCE(MAX(secuencia_movimiento), 0) + 1
            FROM aho_movimiento_ahorro
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;

        return await tx.Conexion.QuerySingleAsync<long>(
            new CommandDefinition(sql, new { cuentaAhorroId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RegistrarMovimientoAhorroYActualizarSaldos(
        ITransaccionUnidadDeTrabajo tx,
        Guid movimientoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        string naturaleza,
        long valorCentavos,
        long saldoResultanteCentavos,
        long deltaSaldoContableCentavos,
        DateOnly fechaValor,
        long secuenciaMovimiento,
        Guid? revierteMovimientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlInsertarMov = """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id,
                naturaleza, valor, saldo_resultante, fecha_valor,
                secuencia_movimiento, revierte_movimiento_id
            ) VALUES (
                @movimientoId, @transaccionId, @cuentaAhorroId, @versionProductoId,
                @naturaleza, @valorCentavos, @saldoResultanteCentavos, @fechaValor,
                @secuenciaMovimiento, @revierteMovimientoId
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlInsertarMov,
                new
                {
                    movimientoId,
                    transaccionId,
                    cuentaAhorroId,
                    versionProductoId,
                    naturaleza,
                    valorCentavos,
                    saldoResultanteCentavos,
                    fechaValor,
                    secuenciaMovimiento,
                    revierteMovimientoId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        const string sqlActualizarCuenta = """
            UPDATE aho_cuenta_ahorro
            SET saldo_contable = saldo_contable + @deltaSaldoContableCentavos,
                fecha_ultimo_movimiento = @fechaValor
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlActualizarCuenta,
                new { cuentaAhorroId, deltaSaldoContableCentavos, fechaValor },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<PagoCreditoOriginalDatos?> ObtenerPagoCreditoPorTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT p.pago_id AS PagoId,
                   p.transaccion_id AS TransaccionId,
                   p.credito_id AS CreditoId,
                   c.estado AS EstadoCredito,
                   c.saldo_capital AS SaldoCapitalCreditoCentavos,
                   p.valor AS ValorPagoCentavos
            FROM cre_pago_credito p
            JOIN cre_credito c ON c.credito_id = p.credito_id
            WHERE p.transaccion_id = @transaccionOriginalId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPagoCredito>(
            new CommandDefinition(sql, new { transaccionOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null
            ? null
            : new PagoCreditoOriginalDatos(
                fila.PagoId,
                fila.TransaccionId,
                fila.CreditoId,
                fila.EstadoCredito,
                fila.SaldoCapitalCreditoCentavos,
                fila.ValorPagoCentavos);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FuentePagoCreditoDatos>> ListarFuentesPagoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid pagoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT pago_fuente_id AS PagoFuenteId,
                   tipo_fuente AS TipoFuente,
                   cuenta_ahorro_id AS CuentaAhorroId,
                   cuenta_inst_id AS CuentaInstitucionalId,
                   valor AS ValorCentavos
            FROM cre_pago_fuente
            WHERE pago_id = @pagoId
            ORDER BY pago_fuente_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FuentePagoCreditoDatos>(
            new CommandDefinition(sql, new { pagoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return filas.AsList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DetallePagoCreditoDatos>> ListarDetallesPagoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid pagoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT pago_detalle_id AS PagoDetalleId,
                   cuota_id AS CuotaId,
                   cargo_id AS CargoId,
                   componente AS Componente,
                   valor AS ValorCentavos
            FROM cre_pago_detalle
            WHERE pago_id = @pagoId
            ORDER BY pago_detalle_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaDetallePagoCredito>(
            new CommandDefinition(sql, new { pagoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return
        [
            .. filas.Select(static f => new DetallePagoCreditoDatos(
                f.PagoDetalleId,
                f.CuotaId,
                f.CargoId,
                f.Componente,
                f.ValorCentavos)),
        ];
    }

    /// <inheritdoc />
    public async Task<CuotaCreditoEstadoDatos?> ObtenerCuotaCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cuota_id AS CuotaId,
                   credito_id AS CreditoId,
                   numero AS Numero,
                   vencimiento AS Vencimiento,
                   capital AS CapitalCentavos,
                   interes AS InteresCentavos,
                   capital_pagado AS CapitalPagadoCentavos,
                   interes_pagado AS InteresPagadoCentavos,
                   estado AS Estado
            FROM cre_cuota_credito
            WHERE cuota_id = @cuotaId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCuotaCredito>(
            new CommandDefinition(sql, new { cuotaId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null
            ? null
            : new CuotaCreditoEstadoDatos(
                fila.CuotaId,
                fila.CreditoId,
                fila.Numero,
                fila.Vencimiento,
                fila.CapitalCentavos,
                fila.InteresCentavos,
                fila.CapitalPagadoCentavos,
                fila.InteresPagadoCentavos,
                fila.Estado);
    }

    /// <inheritdoc />
    public async Task ActualizarCuotaCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        long capitalPagadoCentavos,
        long interesPagadoCentavos,
        string estado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_cuota_credito
            SET capital_pagado = @capitalPagadoCentavos,
                interes_pagado = @interesPagadoCentavos,
                estado = @estado
            WHERE cuota_id = @cuotaId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { cuotaId, capitalPagadoCentavos, interesPagadoCentavos, estado },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> RestaurarCargoCreditoMora(
        ITransaccionUnidadDeTrabajo tx,
        Guid cargoId,
        long montoRevertirCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_cargo_credito
            SET pagado = pagado - @montoRevertirCentavos
            WHERE cargo_id = @cargoId
              AND pagado >= @montoRevertirCentavos;
            """;

        var filas = await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { cargoId, montoRevertirCentavos },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        return filas == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteOperacionPosteriorVigenteEnCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        Guid pagoId,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM cre_pago_credito p2
                JOIN tes_transaccion t2 ON t2.transaccion_id = p2.transaccion_id
                JOIN tes_transaccion t1 ON t1.transaccion_id = @transaccionOriginalId
                WHERE p2.credito_id = @creditoId
                  AND p2.pago_id <> @pagoId
                  AND t2.estado = 'V'
                  AND (t2.fecha_hora_real > t1.fecha_hora_real
                       OR (t2.fecha_hora_real = t1.fecha_hora_real AND p2.pago_id > @pagoId))
            ) OR EXISTS (
                SELECT 1
                FROM cre_cancelacion_anticipada ca
                JOIN tes_transaccion t1 ON t1.transaccion_id = @transaccionOriginalId
                WHERE ca.credito_id = @creditoId
                  AND ca.fecha >= t1.fecha_contable
            ) OR EXISTS (
                SELECT 1
                FROM cre_credito_alivio al
                WHERE al.credito_id = @creditoId
            ) THEN 1 ELSE 0 END;
            """;

        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                sql,
                new { creditoId, pagoId, transaccionOriginalId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false) != 0;
    }

    /// <inheritdoc />
    public async Task ActualizarCreditoTrasReversoPago(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        long saldoCapitalCentavos,
        string estado,
        DateOnly? fechaOperativa = null,
        long interesRevertidoCentavos = 0L,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        if (fechaOperativa is null)
        {
            const string sqlBasico = """
                UPDATE cre_credito
                SET saldo_capital = @saldoCapitalCentavos,
                    interes_devengado = interes_devengado + @interesRevertidoCentavos,
                    estado = @estado
                WHERE credito_id = @creditoId;
                """;

            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlBasico,
                    new { creditoId, saldoCapitalCentavos, interesRevertidoCentavos, estado },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
            return;
        }

        const string sqlConCartera = """
            UPDATE cre_credito
            SET saldo_capital = @saldoCapitalCentavos,
                interes_devengado = interes_devengado + @interesRevertidoCentavos,
                estado = @estado,
                capital_vencido = COALESCE((
                    SELECT SUM(capital - capital_pagado)
                    FROM cre_cuota_credito
                    WHERE credito_id = @creditoId
                      AND capital > capital_pagado
                      AND vencimiento < @fechaOperativa
                ), 0),
                dias_mora = COALESCE((
                    SELECT CAST(MAX(julianday(@fechaOperativa) - julianday(vencimiento)) AS INTEGER)
                    FROM cre_cuota_credito
                    WHERE credito_id = @creditoId
                      AND capital > capital_pagado
                      AND vencimiento < @fechaOperativa
                ), 0),
                estado_cartera = CASE
                    WHEN EXISTS (
                        SELECT 1
                        FROM cre_cuota_credito
                        WHERE credito_id = @creditoId
                          AND capital > capital_pagado
                          AND vencimiento < @fechaOperativa
                    ) THEN 'VENCIDA'
                    ELSE 'POR_VENCER'
                END
            WHERE credito_id = @creditoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlConCartera,
                new
                {
                    creditoId,
                    saldoCapitalCentavos,
                    interesRevertidoCentavos,
                    estado,
                    fechaOperativa = fechaOperativa.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid intencionId,
        string comandoId,
        string operacion,
        string cargaJson,
        string huella,
        Guid solicitudAprobacionId,
        Guid solicitadoPor,
        DateTimeOffset solicitadoEnUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        Guid transaccionOriginalId = Guid.Empty;
        Guid? turnoIdPayload = null;
        using (var doc = JsonDocument.Parse(cargaJson))
        {
            if (doc.RootElement.TryGetProperty("TransaccionOriginalId", out var propTx) && propTx.ValueKind == JsonValueKind.String &&
                Guid.TryParse(propTx.GetString(), out var parsedTx))
            {
                transaccionOriginalId = parsedTx;
            }

            if (doc.RootElement.TryGetProperty("TurnoId", out var propTurno) && propTurno.ValueKind == JsonValueKind.String &&
                Guid.TryParse(propTurno.GetString(), out var parsedTurno) && parsedTurno != Guid.Empty)
            {
                turnoIdPayload = parsedTurno;
            }
        }

        var origDatos = transaccionOriginalId != Guid.Empty
            ? await tx.Conexion.QuerySingleOrDefaultAsync<FilaIntencionTransaccion>(
                new CommandDefinition(
                    "SELECT valor AS ValorCentavos, turno_id AS TurnoId, fecha_contable AS FechaContable FROM tes_transaccion WHERE transaccion_id = @id LIMIT 1;",
                    new { id = transaccionOriginalId },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false)
            : null;

        var fechaOperativaTexto = origDatos?.FechaContable
            ?? await tx.Conexion.ExecuteScalarAsync<string?>(
                new CommandDefinition(
                    "SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado = 'ABIERTA' ORDER BY fecha_negocio DESC LIMIT 1;",
                    transaction: tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false)
            ?? solicitadoEnUtc.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var montoCentavos = origDatos?.ValorCentavos > 0 ? origDatos.ValorCentavos : 1L;
        var turnoEfectivoId = turnoIdPayload ?? origDatos?.TurnoId;
        var registroId = transaccionOriginalId != Guid.Empty ? transaccionOriginalId.ToString("D", CultureInfo.InvariantCulture) : intencionId.ToString("D", CultureInfo.InvariantCulture);

        const string sql = """
            INSERT INTO aud_intencion_financiera (
                intencion_financiera_id, version, tipo_operacion, cuenta_id, version_producto_id,
                monto_centavos, turno_id, fecha_operativa, solicitante_id,
                payload_canonico_json, huella_intencion, creada_en
            ) VALUES (
                @intencionId, 1, @operacion, NULL, NULL,
                @montoCentavos, @turnoEfectivoId, @fechaOperativaTexto, @solicitadoPor,
                @cargaJson, @huellaNormalizada, @solicitadoEnUtc
            );

            INSERT INTO aud_solicitud_aprobacion (
                solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id,
                aprobador_id, estado, fecha_solicitud, fecha_resolucion, intencion_financiera_id
            ) VALUES (
                @solicitudAprobacionId, @operacion, 'tes_transaccion', @registroId, @solicitadoPor,
                NULL, 'PENDIENTE', @solicitadoEnUtc, NULL, @intencionId
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    intencionId,
                    operacion,
                    montoCentavos,
                    turnoEfectivoId = turnoEfectivoId?.ToString("D", CultureInfo.InvariantCulture),
                    fechaOperativaTexto,
                    solicitadoPor,
                    cargaJson,
                    huellaNormalizada = huella.Trim().ToLowerInvariant(),
                    solicitadoEnUtc = solicitadoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    solicitudAprobacionId,
                    registroId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed record FilaIntencionTransaccion(long ValorCentavos, Guid? TurnoId, string FechaContable);

    /// <inheritdoc />
    public async Task<CargoSocioEstadoDatos?> ResolverCargoSocioParaReverso(
        ITransaccionUnidadDeTrabajo tx,
        Guid? cargoSocioIdOpcional,
        Guid asientoOriginalId,
        Guid? socioId,
        string? documentoSoporte,
        long valorCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlPorId = """
            SELECT cargo_socio_id AS CargoSocioId,
                   socio_id AS SocioId,
                   valor AS ValorCentavos,
                   pagado AS PagadoCentavos,
                   estado AS Estado
            FROM per_cargo_socio
            WHERE cargo_socio_id = @cargoSocioId
            LIMIT 1;
            """;

        if (cargoSocioIdOpcional is { } idExplicito && idExplicito != Guid.Empty)
        {
            var porId = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCargoSocio>(
                new CommandDefinition(sqlPorId, new { cargoSocioId = idExplicito }, tx.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);
            return MapearCargo(porId);
        }

        if (!string.IsNullOrWhiteSpace(documentoSoporte) && Guid.TryParseExact(documentoSoporte.Trim(), "D", out var idDoc))
        {
            var porDoc = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCargoSocio>(
                new CommandDefinition(sqlPorId, new { cargoSocioId = idDoc }, tx.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);
            if (porDoc is not null)
            {
                return MapearCargo(porDoc);
            }
        }

        const string sqlReferenciasAsiento = """
            SELECT referencia
            FROM con_asiento_detalle
            WHERE asiento_id = @asientoOriginalId
              AND referencia IS NOT NULL;
            """;

        var referencias = await tx.Conexion.QueryAsync<string>(
            new CommandDefinition(sqlReferenciasAsiento, new { asientoOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        foreach (var referencia in referencias)
        {
            if (Guid.TryParseExact(referencia.Trim(), "D", out var idRef))
            {
                var porRef = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCargoSocio>(
                    new CommandDefinition(sqlPorId, new { cargoSocioId = idRef }, tx.Transaccion, cancellationToken: ct))
                    .ConfigureAwait(false);
                if (porRef is not null)
                {
                    return MapearCargo(porRef);
                }
            }
        }

        if (socioId is { } sid && sid != Guid.Empty)
        {
            const string sqlPorSocio = """
                SELECT cargo_socio_id AS CargoSocioId,
                       socio_id AS SocioId,
                       valor AS ValorCentavos,
                       pagado AS PagadoCentavos,
                       estado AS Estado
                FROM per_cargo_socio
                WHERE socio_id = @socioId
                  AND estado IN ('PAGADO', 'PENDIENTE')
                  AND pagado >= @valorCentavos
                ORDER BY fecha DESC, cargo_socio_id DESC
                LIMIT 1;
                """;

            var porSocio = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCargoSocio>(
                new CommandDefinition(sqlPorSocio, new { socioId = sid, valorCentavos }, tx.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);
            return MapearCargo(porSocio);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task RestaurarCargoSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid cargoSocioId,
        long nuevoPagadoCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE per_cargo_socio
            SET pagado = @nuevoPagadoCentavos,
                estado = 'PENDIENTE'
            WHERE cargo_socio_id = @cargoSocioId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { cargoSocioId, nuevoPagadoCentavos }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DesembolsoParaAnulacionDatos?> ObtenerDesembolsoParaAnulacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT d.desembolso_id AS DesembolsoId,
                   c.credito_id AS CreditoId,
                   c.numero_operacion AS NumeroOperacion,
                   c.socio_id AS SocioId,
                   c.producto_id AS ProductoId,
                   p.segmento_id AS SegmentoId,
                   c.estado AS EstadoCredito,
                   c.estado_cartera AS EstadoCartera,
                   c.saldo_capital AS SaldoCapitalCentavos,
                   d.transaccion_id AS TransaccionDesembolsoId,
                   d.cuenta_ahorro_id AS CuentaAhorroId,
                   a.estado AS EstadoCuentaAhorro,
                   a.saldo_contable AS SaldoContableCuentaCentavos,
                   a.saldo_bloqueado AS SaldoBloqueadoCuentaCentavos,
                   d.valor_bruto AS ValorBrutoCentavos,
                   d.valor_neto AS ValorNetoCentavos,
                   d.fecha AS FechaDesembolso
            FROM cre_desembolso d
            JOIN cre_credito c ON c.credito_id = d.credito_id
            JOIN cre_producto_credito p ON p.producto_id = c.producto_id
            JOIN aho_cuenta_ahorro a ON a.cuenta_ahorro_id = d.cuenta_ahorro_id
            WHERE c.credito_id = @creditoId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaDesembolsoAnulacion>(
            new CommandDefinition(sql, new { creditoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null
            ? null
            : new DesembolsoParaAnulacionDatos(
                fila.DesembolsoId,
                fila.CreditoId,
                fila.NumeroOperacion,
                fila.SocioId,
                fila.ProductoId,
                fila.SegmentoId,
                fila.EstadoCredito,
                fila.EstadoCartera,
                fila.SaldoCapitalCentavos,
                fila.TransaccionDesembolsoId,
                fila.CuentaAhorroId,
                fila.EstadoCuentaAhorro,
                fila.SaldoContableCuentaCentavos,
                fila.SaldoBloqueadoCuentaCentavos,
                fila.ValorBrutoCentavos,
                fila.ValorNetoCentavos,
                fila.FechaDesembolso);
    }

    /// <inheritdoc />
    public async Task<int> ContarPagosVigentesCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COUNT(*)
            FROM cre_pago_credito p
            JOIN tes_transaccion t ON t.transaccion_id = p.transaccion_id
            WHERE p.credito_id = @creditoId
              AND t.estado = 'V';
            """;

        return await tx.Conexion.QuerySingleAsync<int>(
            new CommandDefinition(sql, new { creditoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<long> ObtenerTotalBloqueadoVigenteCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COALESCE(SUM(valor), 0)
            FROM aho_bloqueo_ahorro
            WHERE cuenta_ahorro_id = @cuentaAhorroId
              AND estado = 'VIGENTE';
            """;

        return await tx.Conexion.QuerySingleAsync<long>(
            new CommandDefinition(sql, new { cuentaAhorroId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<(Guid VersionProductoId, long MontoAcreditadoCentavos)?> ResolverMovimientoDesembolso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionDesembolsoId,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT version_producto_id AS VersionProductoId,
                   valor AS MontoAcreditadoCentavos
            FROM aho_movimiento_ahorro
            WHERE transaccion_id = @transaccionDesembolsoId
              AND cuenta_ahorro_id = @cuentaAhorroId
              AND naturaleza = 'C'
            ORDER BY secuencia_movimiento DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaMovimientoDesembolso>(
            new CommandDefinition(
                sql,
                new { transaccionDesembolsoId, cuentaAhorroId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : (fila.VersionProductoId, fila.MontoAcreditadoCentavos);
    }

    private sealed class FilaMovimientoDesembolso
    {
        public Guid VersionProductoId { get; init; }
        public long MontoAcreditadoCentavos { get; init; }
    }

    /// <inheritdoc />
    public async Task<Guid?> ResolverVersionDeDesembolso(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionDesembolsoId,
        Guid cuentaAhorroId,
        long valorNetoCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlMovimientoDesembolso = """
            SELECT version_producto_id
            FROM aho_movimiento_ahorro
            WHERE transaccion_id = @transaccionDesembolsoId
              AND cuenta_ahorro_id = @cuentaAhorroId
              AND naturaleza = 'C'
            ORDER BY secuencia_movimiento DESC
            LIMIT 1;
            """;

        var versionOriginal = await tx.Conexion.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(
                sqlMovimientoDesembolso,
                new { transaccionDesembolsoId, cuentaAhorroId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (versionOriginal is { } compOrig)
        {
            var saldoOrig = await ObtenerSaldoActualCuenta(tx, cuentaAhorroId, compOrig, ct).ConfigureAwait(false);
            if (saldoOrig >= valorNetoCentavos)
            {
                return compOrig;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BloqueoGarantiaCreditoDatos>> ListarBloqueosGarantiaVigentesPorCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT bloqueo_id AS BloqueoId,
                   cuenta_ahorro_id AS CuentaAhorroId,
                   tipo AS Tipo,
                   valor AS ValorCentavos,
                   desde AS Desde
            FROM aho_bloqueo_ahorro
            WHERE credito_id = @creditoId
              AND estado = 'VIGENTE'
              AND tipo IN ('ENCAJE_CREDITO', 'GARANTE')
              AND cuenta_ahorro_id IS NOT NULL
            ORDER BY desde ASC, bloqueo_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaBloqueoGarantia>(
            new CommandDefinition(sql, new { creditoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return
        [
            .. filas.Select(static f => new BloqueoGarantiaCreditoDatos(
                f.BloqueoId,
                f.CuentaAhorroId,
                f.Tipo,
                f.ValorCentavos,
                f.Desde)),
        ];
    }

    /// <inheritdoc />
    public async Task LiberarGarantiasYBloqueosDeCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        IReadOnlyList<BloqueoGarantiaCreditoDatos> bloqueos,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(bloqueos);

        const string sqlLiberarBloqueo = """
            UPDATE aho_bloqueo_ahorro
            SET estado = 'LIBERADO',
                hasta = @hasta
            WHERE bloqueo_id = @bloqueoId
              AND estado = 'VIGENTE';
            """;

        var cuentasAfectadas = new HashSet<Guid>();
        foreach (var bloqueo in bloqueos)
        {
            var hasta = fechaOperativa >= bloqueo.Desde ? fechaOperativa : bloqueo.Desde;
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlLiberarBloqueo,
                    new { bloqueoId = bloqueo.BloqueoId, hasta },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
            cuentasAfectadas.Add(bloqueo.CuentaAhorroId);
        }

        const string sqlRecalcularBloqueado = """
            UPDATE aho_cuenta_ahorro
            SET saldo_bloqueado = COALESCE((
                SELECT SUM(b.valor)
                FROM aho_bloqueo_ahorro b
                WHERE b.cuenta_ahorro_id = @cuentaAhorroId
                  AND b.estado = 'VIGENTE'
            ), 0)
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;

        foreach (var cuentaId in cuentasAfectadas)
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlRecalcularBloqueado,
                    new { cuentaAhorroId = cuentaId },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        const string sqlCerrarGarantiasReales = """
            UPDATE cre_credito_garantia
            SET hasta = CASE WHEN @fechaTexto >= desde THEN @fechaTexto ELSE desde END
            WHERE credito_id = @creditoId
              AND hasta IS NULL;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlCerrarGarantiasReales,
                new
                {
                    creditoId,
                    fechaTexto = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task CancelarCreditoPorAnulacionDesembolso(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_credito
            SET estado = 'CANCELADO',
                saldo_capital = 0,
                capital_vencido = 0,
                dias_mora = 0
            WHERE credito_id = @creditoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { creditoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    private sealed class FilaTransaccionReverso
    {
        public Guid TransaccionId { get; init; }
        public string Comprobante { get; init; } = string.Empty;
        public Guid? TurnoId { get; init; }
        public Guid TipoId { get; init; }
        public string CodigoTipo { get; init; } = string.Empty;
        public string ModuloTipo { get; init; } = string.Empty;
        public string NaturalezaTipo { get; init; } = string.Empty;
        public long AfectaEfectivo { get; init; }
        public long PermitidaNorma { get; init; }
        public long RequiereDobleFirma { get; init; }
        public long MontoDobleFirmaCentavos { get; init; }
        public Guid? SocioId { get; init; }
        public Guid? ProveedorId { get; init; }
        public string? DocumentoSoporte { get; init; }
        public DateOnly FechaContable { get; init; }
        public long ValorCentavos { get; init; }
        public string Estado { get; init; } = string.Empty;
        public Guid? ReversaDeId { get; init; }
        public Guid AsientoId { get; init; }
        public long TieneReversoRegistrado { get; init; }
    }

    private static CargoSocioEstadoDatos? MapearCargo(FilaCargoSocio? fila) =>
        fila is null
            ? null
            : new CargoSocioEstadoDatos(
                fila.CargoSocioId,
                fila.SocioId,
                fila.ValorCentavos,
                fila.PagadoCentavos,
                fila.Estado);

    private sealed class FilaTipoTransaccion
    {
        public Guid TipoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Modulo { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public bool AfectaEfectivo { get; init; }
        public bool PermitidaNorma { get; init; }
        public bool RequiereDobleFirma { get; init; }
        public Dinero MontoDobleFirma { get; init; }
    }

    private sealed class FilaMovimientoAhorro
    {
        public Guid MovimientoId { get; init; }
        public Guid TransaccionId { get; init; }
        public Guid CuentaAhorroId { get; init; }
        public string EstadoCuenta { get; init; } = string.Empty;
        public long SaldoContableCuentaCentavos { get; init; }
        public long SaldoBloqueadoCuentaCentavos { get; init; }
        public Guid VersionProductoId { get; init; }
        public string Naturaleza { get; init; } = string.Empty;
        public long ValorCentavos { get; init; }
        public long SaldoResultanteOriginalCentavos { get; init; }
        public DateOnly FechaValor { get; init; }
        public long SecuenciaMovimiento { get; init; }
        public long SaldoMinimoContratoCentavos { get; init; }
    }

    private sealed class FilaPagoCredito
    {
        public Guid PagoId { get; init; }
        public Guid TransaccionId { get; init; }
        public Guid CreditoId { get; init; }
        public string EstadoCredito { get; init; } = string.Empty;
        public long SaldoCapitalCreditoCentavos { get; init; }
        public long ValorPagoCentavos { get; init; }
    }

    private sealed class FilaDetallePagoCredito
    {
        public Guid PagoDetalleId { get; init; }
        public Guid CuotaId { get; init; }
        public Guid? CargoId { get; init; }
        public string Componente { get; init; } = string.Empty;
        public long ValorCentavos { get; init; }
    }

    private sealed class FilaCuotaCredito
    {
        public Guid CuotaId { get; init; }
        public Guid CreditoId { get; init; }
        public long Numero { get; init; }
        public DateOnly Vencimiento { get; init; }
        public long CapitalCentavos { get; init; }
        public long InteresCentavos { get; init; }
        public long CapitalPagadoCentavos { get; init; }
        public long InteresPagadoCentavos { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaCargoSocio
    {
        public Guid CargoSocioId { get; init; }
        public Guid? SocioId { get; init; }
        public long ValorCentavos { get; init; }
        public long PagadoCentavos { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaDesembolsoAnulacion
    {
        public Guid DesembolsoId { get; init; }
        public Guid CreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SocioId { get; init; }
        public Guid ProductoId { get; init; }
        public Guid SegmentoId { get; init; }
        public string EstadoCredito { get; init; } = string.Empty;
        public string EstadoCartera { get; init; } = string.Empty;
        public long SaldoCapitalCentavos { get; init; }
        public Guid TransaccionDesembolsoId { get; init; }
        public Guid CuentaAhorroId { get; init; }
        public string EstadoCuentaAhorro { get; init; } = string.Empty;
        public long SaldoContableCuentaCentavos { get; init; }
        public long SaldoBloqueadoCuentaCentavos { get; init; }
        public long ValorBrutoCentavos { get; init; }
        public long ValorNetoCentavos { get; init; }
        public DateOnly FechaDesembolso { get; init; }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MovimientoAportacionOriginalDatos>> ListarMovimientosAportacionDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT m.movimiento_id AS MovimientoId,
                   m.transaccion_id AS TransaccionId,
                   m.cuenta_aportacion_id AS CuentaAportacionId,
                   m.version_producto_id AS VersionProductoId,
                   v.valor_nominal AS ValorNominalCentavos,
                   c.estado AS EstadoCuenta,
                   c.capital_aportado AS CapitalAportadoActualCentavos,
                   m.naturaleza AS Naturaleza,
                   m.valor AS ValorCentavos,
                   m.fecha_valor AS FechaValor
            FROM apo_movimiento_aportacion m
            JOIN apo_cuenta_aportacion c ON c.cuenta_aportacion_id = m.cuenta_aportacion_id
            JOIN apo_version_producto v ON v.version_producto_id = m.version_producto_id
            WHERE m.transaccion_id = @transaccionOriginalId
            ORDER BY m.secuencia_movimiento ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<MovimientoAportacionOriginalDatos>(
            new CommandDefinition(sql, new { transaccionOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return filas.AsList();
    }

    /// <inheritdoc />
    public async Task RegistrarCompensacionAportacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid movimientoCompensacionId,
        Guid transaccionReversoId,
        Guid movimientoOriginalId,
        Guid cuentaAportacionId,
        Guid versionProductoId,
        string naturalezaContraria,
        long valorCentavos,
        long nuevoCapitalCentavos,
        int nuevosCertificados,
        long nuevoRemanenteCentavos,
        DateOnly fechaValor,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlSeq = """
            SELECT COALESCE(MAX(secuencia_movimiento), 0) + 1
            FROM apo_movimiento_aportacion
            WHERE cuenta_aportacion_id = @cuentaAportacionId;
            """;
        var secuencia = await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sqlSeq, new { cuentaAportacionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        const string sqlInsert = """
            INSERT INTO apo_movimiento_aportacion (
                movimiento_id, transaccion_id, cuenta_aportacion_id, version_producto_id,
                naturaleza, valor, saldo_resultante, certificados_emitidos,
                fecha_valor, secuencia_movimiento, revierte_movimiento_id
            ) VALUES (
                @movimientoId, @transaccionId, @cuentaAportacionId, @versionProductoId,
                @naturaleza, @valor, @saldoResultante, 0,
                @fechaValor, @secuencia, @revierteId
            );
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlInsert,
                new
                {
                    movimientoId = movimientoCompensacionId,
                    transaccionId = transaccionReversoId,
                    cuentaAportacionId,
                    versionProductoId,
                    naturaleza = naturalezaContraria,
                    valor = valorCentavos,
                    saldoResultante = nuevoCapitalCentavos,
                    fechaValor,
                    secuencia,
                    revierteId = movimientoOriginalId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        const string sqlUpdate = """
            UPDATE apo_cuenta_aportacion
            SET capital_aportado = @nuevoCapitalCentavos,
                certificados_emitidos = @nuevosCertificados,
                remanente_pendiente = @nuevoRemanenteCentavos
            WHERE cuenta_aportacion_id = @cuentaAportacionId;
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlUpdate,
                new
                {
                    cuentaAportacionId,
                    nuevoCapitalCentavos,
                    nuevosCertificados,
                    nuevoRemanenteCentavos,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MovimientoFondoOriginalDatos>> ListarMovimientosFondoDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT m.movimiento_fondo_id AS MovimientoFondoId,
                   m.fondo_id AS FondoId,
                   m.transaccion_id AS TransaccionId,
                   m.socio_id AS SocioId,
                   m.tipo_movimiento AS TipoMovimiento,
                   m.naturaleza AS Naturaleza,
                   m.valor AS ValorCentavos,
                   f.saldo_disponible AS SaldoDisponibleFondoCentavos,
                   m.fecha_valor AS FechaValor
            FROM fon_movimiento_fondo m
            JOIN fon_fondo_institucional f ON f.fondo_id = m.fondo_id
            WHERE m.transaccion_id = @transaccionOriginalId
            ORDER BY m.rowid ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<MovimientoFondoOriginalDatos>(
            new CommandDefinition(sql, new { transaccionOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return filas.AsList();
    }

    /// <inheritdoc />
    public async Task RegistrarCompensacionFondo(
        ITransaccionUnidadDeTrabajo tx,
        Guid movimientoCompensacionId,
        Guid transaccionReversoId,
        Guid fondoId,
        Guid? socioId,
        string naturalezaContraria,
        long valorCentavos,
        long nuevoSaldoDisponibleCentavos,
        DateOnly fechaValor,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlInsert = """
            INSERT INTO fon_movimiento_fondo (
                movimiento_fondo_id, fondo_id, transaccion_id, socio_id,
                tipo_movimiento, naturaleza, valor, saldo_resultante, evento_clave, fecha_valor
            ) VALUES (
                @movimientoCompensacionId, @fondoId, @transaccionReversoId, @socioId,
                'AJUSTE', @naturalezaContraria, @valorCentavos, @nuevoSaldoDisponibleCentavos, NULL, @fechaValor
            );
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlInsert,
                new
                {
                    movimientoCompensacionId,
                    fondoId,
                    transaccionReversoId,
                    socioId,
                    naturalezaContraria,
                    valorCentavos,
                    nuevoSaldoDisponibleCentavos,
                    fechaValor,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        const string sqlUpdate = """
            UPDATE fon_fondo_institucional
            SET saldo_disponible = @nuevoSaldoDisponibleCentavos
            WHERE fondo_id = @fondoId;
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlUpdate,
                new { fondoId, nuevoSaldoDisponibleCentavos },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AplicacionRecaudacionOriginalDatos>> ListarAplicacionesRecaudacionDeTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT aplicacion_id AS AplicacionId,
                   transaccion_id AS TransaccionId,
                   politica_cuota_id AS PoliticaCuotaId,
                   socio_id AS SocioId,
                   tipo_destino AS TipoDestino,
                   destino_id AS DestinoId,
                   valor AS ValorCentavos
            FROM rec_recaudacion_aplicacion
            WHERE transaccion_id = @transaccionOriginalId
            ORDER BY rowid ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<AplicacionRecaudacionOriginalDatos>(
            new CommandDefinition(sql, new { transaccionOriginalId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return filas.AsList();
    }

    private sealed class FilaBloqueoGarantia
    {
        public Guid BloqueoId { get; init; }
        public Guid CuentaAhorroId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public long ValorCentavos { get; init; }
        public DateOnly Desde { get; init; }
    }
}
