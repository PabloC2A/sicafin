using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Tesoreria;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TesoreriaEInversiones;

/// <summary>
/// Repositorio Dapper de <see cref="CuentaInstitucional"/>, <see cref="MovimientoBancario"/> y
/// <see cref="ConciliacionBancaria"/> (<c>tes_cuenta_institucional</c>, <c>tes_movimiento_bancario</c>,
/// <c>tes_conciliacion_bancaria</c>; <c>SCRUM-98</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CuentaInstitucionalRepositorio : ICuentaInstitucionalRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public CuentaInstitucionalRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<bool> ExisteCuentaContableMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM con_plan_cuenta
                WHERE cuenta_contable_id = @cuentaContableId
                  AND movimiento = 1
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { cuentaContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) != 0L;
    }

    /// <inheritdoc />
    public async Task<CuentaInstitucional?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaInstId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT cuenta_inst_id AS CuentaInstId,
                   entidad_sfn_id AS EntidadSfnId,
                   numero AS Numero,
                   tipo AS Tipo,
                   firmas_autorizadas AS FirmasAutorizadas,
                   cuenta_contable_id AS CuentaContableId
            FROM tes_cuenta_institucional
            WHERE cuenta_inst_id = @cuentaInstId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCuentaInstitucional>(
            new CommandDefinition(sql, new { cuentaInstId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : CuentaInstitucional.Reconstruir(
                fila.CuentaInstId,
                fila.EntidadSfnId,
                fila.Numero,
                fila.Tipo,
                fila.FirmasAutorizadas,
                fila.CuentaContableId);
    }

    /// <inheritdoc />
    public async Task<CuentaInstitucional?> ObtenerPorEntidadYNumero(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid entidadSfnId,
        string numero,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT cuenta_inst_id AS CuentaInstId,
                   entidad_sfn_id AS EntidadSfnId,
                   numero AS Numero,
                   tipo AS Tipo,
                   firmas_autorizadas AS FirmasAutorizadas,
                   cuenta_contable_id AS CuentaContableId
            FROM tes_cuenta_institucional
            WHERE entidad_sfn_id = @entidadSfnId
              AND numero = @numero
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCuentaInstitucional>(
            new CommandDefinition(sql, new { entidadSfnId, numero }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : CuentaInstitucional.Reconstruir(
                fila.CuentaInstId,
                fila.EntidadSfnId,
                fila.Numero,
                fila.Tipo,
                fila.FirmasAutorizadas,
                fila.CuentaContableId);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaInstitucional cuenta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);

        const string sql = """
            INSERT INTO tes_cuenta_institucional (
                cuenta_inst_id, entidad_sfn_id, numero, tipo, firmas_autorizadas, cuenta_contable_id
            ) VALUES (
                @cuentaInstId, @entidadSfnId, @numero, @tipo, @firmasAutorizadas, @cuentaContableId
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    cuentaInstId = cuenta.CuentaInstId,
                    entidadSfnId = cuenta.EntidadSfnId,
                    numero = cuenta.Numero,
                    tipo = cuenta.Tipo,
                    firmasAutorizadas = cuenta.FirmasAutorizadas,
                    cuentaContableId = cuenta.CuentaContableId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteTransaccionVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid transaccionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM tes_transaccion
                WHERE transaccion_id = @transaccionId
                  AND estado = 'V'
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { transaccionId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) != 0L;
    }

    /// <inheritdoc />
    public async Task InsertarMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        MovimientoBancario movimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(movimiento);

        const string sql = """
            INSERT INTO tes_movimiento_bancario (
                mov_banco_id, tipo, cuenta_inst_id, transaccion_id, fecha, valor, referencia
            ) VALUES (
                @movBancoId, @tipo, @cuentaInstId, @transaccionId, @fecha, @valor, @referencia
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    movBancoId = movimiento.MovBancoId,
                    tipo = movimiento.Tipo,
                    cuentaInstId = movimiento.CuentaInstId,
                    transaccionId = movimiento.TransaccionId,
                    fecha = movimiento.Fecha,
                    valor = movimiento.Valor,
                    referencia = movimiento.Referencia,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MovimientoBancario>> ListarMovimientosPorPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaInstId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT mov_banco_id AS MovBancoId,
                   tipo AS Tipo,
                   cuenta_inst_id AS CuentaInstId,
                   transaccion_id AS TransaccionId,
                   fecha AS Fecha,
                   valor AS Valor,
                   referencia AS Referencia
            FROM tes_movimiento_bancario
            WHERE cuenta_inst_id = @cuentaInstId
              AND fecha >= @desde
              AND fecha <= @hasta
            ORDER BY fecha ASC, mov_banco_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaMovimientoBancario>(
            new CommandDefinition(sql, new { cuentaInstId, desde, hasta }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => MovimientoBancario.Reconstruir(
                f.MovBancoId,
                f.Tipo,
                f.CuentaInstId,
                f.TransaccionId,
                f.Fecha,
                f.Valor,
                f.Referencia))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<Dinero> ObtenerSaldoLibrosAlCorte(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT COALESCE(SUM(
                CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END
            ), 0)
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            WHERE d.cuenta_contable_id = @cuentaContableId
              AND a.estado = 'APROBADO'
              AND a.fecha <= @fechaCorte;
            """;

        var saldoCentavos = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { cuentaContableId, fechaCorte }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return Dinero.DeCentavos(saldoCentavos);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MovimientoContableCuenta>> ListarMovimientosContablesPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT a.asiento_id AS AsientoId,
                   t.transaccion_id AS TransaccionId,
                   a.fecha AS FechaContable,
                   d.debe AS Debe,
                   d.haber AS Haber,
                   COALESCE(d.referencia, a.glosa) AS Referencia,
                   pc.naturaleza AS NaturalezaCuenta
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            LEFT JOIN tes_transaccion t ON t.asiento_id = a.asiento_id AND t.estado = 'V'
            WHERE d.cuenta_contable_id = @cuentaContableId
              AND a.estado = 'APROBADO'
              AND a.fecha >= @desde
              AND a.fecha <= @hasta
            ORDER BY a.fecha ASC, a.asiento_id ASC, d.detalle_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaMovimientoContable>(
            new CommandDefinition(sql, new { cuentaContableId, desde, hasta }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new MovimientoContableCuenta(
                f.AsientoId,
                f.TransaccionId,
                f.FechaContable,
                f.Debe,
                f.Haber,
                f.Referencia,
                f.NaturalezaCuenta))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarConciliacion(
        ITransaccionUnidadDeTrabajo transaccion,
        ConciliacionBancaria conciliacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(conciliacion);

        const string sql = """
            INSERT INTO tes_conciliacion_bancaria (
                conciliacion_id, cuenta_inst_id, periodo,
                saldo_estado_cuenta, saldo_libros, diferencia,
                elaborado_por, revisado_por
            ) VALUES (
                @conciliacionId, @cuentaInstId, @periodo,
                @saldoEstadoCuenta, @saldoLibros, @diferencia,
                @elaboradoPor, @revisadoPor
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    conciliacionId = conciliacion.ConciliacionId,
                    cuentaInstId = conciliacion.CuentaInstId,
                    periodo = conciliacion.Periodo,
                    saldoEstadoCuenta = conciliacion.SaldoEstadoCuenta,
                    saldoLibros = conciliacion.SaldoLibros,
                    diferencia = conciliacion.Diferencia,
                    elaboradoPor = conciliacion.ElaboradoPor,
                    revisadoPor = conciliacion.RevisadoPor,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ConciliacionBancaria?> ObtenerConciliacionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid conciliacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT conciliacion_id AS ConciliacionId,
                   cuenta_inst_id AS CuentaInstId,
                   periodo AS Periodo,
                   saldo_estado_cuenta AS SaldoEstadoCuenta,
                   saldo_libros AS SaldoLibros,
                   diferencia AS Diferencia,
                   elaborado_por AS ElaboradoPor,
                   revisado_por AS RevisadoPor
            FROM tes_conciliacion_bancaria
            WHERE conciliacion_id = @conciliacionId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaConciliacion>(
            new CommandDefinition(sql, new { conciliacionId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : ConciliacionBancaria.Reconstruir(
                fila.ConciliacionId,
                fila.CuentaInstId,
                fila.Periodo,
                fila.SaldoEstadoCuenta,
                fila.SaldoLibros,
                fila.Diferencia,
                fila.ElaboradoPor,
                fila.RevisadoPor);
    }

    private sealed class FilaCuentaInstitucional
    {
        public Guid CuentaInstId { get; init; }
        public Guid EntidadSfnId { get; init; }
        public string Numero { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public string FirmasAutorizadas { get; init; } = string.Empty;
        public Guid CuentaContableId { get; init; }
    }

    private sealed class FilaMovimientoBancario
    {
        public Guid MovBancoId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public Guid CuentaInstId { get; init; }
        public Guid? TransaccionId { get; init; }
        public DateOnly Fecha { get; init; }
        public Dinero Valor { get; init; }
        public string? Referencia { get; init; }
    }

    private sealed class FilaMovimientoContable
    {
        public Guid AsientoId { get; init; }
        public Guid? TransaccionId { get; init; }
        public DateOnly FechaContable { get; init; }
        public Dinero Debe { get; init; }
        public Dinero Haber { get; init; }
        public string? Referencia { get; init; }
        public string NaturalezaCuenta { get; init; } = "D";
    }

    private sealed class FilaConciliacion
    {
        public Guid ConciliacionId { get; init; }
        public Guid CuentaInstId { get; init; }
        public string Periodo { get; init; } = string.Empty;
        public Dinero SaldoEstadoCuenta { get; init; }
        public Dinero SaldoLibros { get; init; }
        public Dinero Diferencia { get; init; }
        public Guid ElaboradoPor { get; init; }
        public Guid? RevisadoPor { get; init; }
    }
}
