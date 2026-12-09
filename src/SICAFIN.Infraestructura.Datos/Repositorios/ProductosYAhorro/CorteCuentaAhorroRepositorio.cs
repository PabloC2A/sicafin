using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;

/// <summary>Repositorio Dapper sobre <c>aho_corte_cuenta_ahorro</c> (<c>SCRUM-57</c>).</summary>
public sealed class CorteCuentaAhorroRepositorio : ICorteCuentaAhorroRepositorio
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<CorteCuentaAhorro>> CalcularCortesParaCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(periodo);

        var fechaInicio = periodo.FechaInicio;
        var fechaCorte = periodo.FechaCorte;

        const string sql = """
            SELECT c.cuenta_ahorro_id AS CuentaAhorroId,
                   COALESCE((
                       SELECT SUM(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END)
                       FROM aho_movimiento_ahorro m
                       WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id
                         AND m.fecha_valor < @fechaInicio
                   ), 0) AS SaldoInicialCentavos,
                   COALESCE((
                       SELECT SUM(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE 0 END)
                       FROM aho_movimiento_ahorro m
                       WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id
                         AND m.fecha_valor BETWEEN @fechaInicio AND @fechaCorte
                   ), 0) AS ValorIngresosCentavos,
                   COALESCE((
                       SELECT SUM(CASE WHEN m.naturaleza = 'D' THEN m.valor ELSE 0 END)
                       FROM aho_movimiento_ahorro m
                       WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id
                         AND m.fecha_valor BETWEEN @fechaInicio AND @fechaCorte
                   ), 0) AS ValorEgresosCentavos,
                   COALESCE((
                       SELECT COUNT(*)
                       FROM aho_movimiento_ahorro m
                       WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id
                         AND m.naturaleza = 'C'
                         AND m.fecha_valor BETWEEN @fechaInicio AND @fechaCorte
                   ), 0) AS NumeroIngresos,
                   COALESCE((
                       SELECT COUNT(*)
                       FROM aho_movimiento_ahorro m
                       WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id
                         AND m.naturaleza = 'D'
                         AND m.fecha_valor BETWEEN @fechaInicio AND @fechaCorte
                   ), 0) AS NumeroEgresos,
                   c.interes_acumulado AS InteresPorPagarCentavos,
                   COALESCE((
                       SELECT t.tasa_nominal_anual
                       FROM aho_tasa_ahorro t
                       WHERE t.vigente_desde <= @fechaCorte
                         AND (t.vigente_hasta IS NULL OR t.vigente_hasta >= @fechaCorte)
                       ORDER BY t.vigente_desde DESC, t.registrado_en DESC
                       LIMIT 1
                   ), 0) AS TasaVigenteMillonesimas,
                   COALESCE(c.fecha_ultimo_movimiento, c.fecha_apertura) AS FechaUltimaTransaccion,
                   CASE WHEN c.estado = 'CANCELADA' THEN 'NV' ELSE 'VG' END AS EstadoOperacion,
                   c.estado AS EstadoCuenta
            FROM aho_cuenta_ahorro c
            WHERE c.fecha_apertura <= @fechaCorte
            ORDER BY c.cuenta_ahorro_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaCalculoCorte>(
            new CommandDefinition(sql, new { fechaInicio, fechaCorte }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var resultado = new List<CorteCuentaAhorro>();
        foreach (var fila in filas)
        {
            var corte = CorteCuentaAhorro.Crear(
                fila.CuentaAhorroId,
                fechaCorte,
                periodo.PeriodoContableId,
                Dinero.DeCentavos(fila.SaldoInicialCentavos),
                Dinero.DeCentavos(fila.ValorIngresosCentavos),
                Dinero.DeCentavos(fila.ValorEgresosCentavos),
                checked((int)fila.NumeroIngresos),
                checked((int)fila.NumeroEgresos),
                Dinero.DeCentavos(fila.InteresPorPagarCentavos),
                fila.TasaVigenteMillonesimas,
                fila.FechaUltimaTransaccion,
                fila.EstadoOperacion,
                fila.EstadoCuenta);

            if (corte.EsFallo)
            {
                throw new InvalidOperationException(corte.Error.Mensaje);
            }

            resultado.Add(corte.Valor);
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task InsertarLote(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CorteCuentaAhorro> cortes,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cortes);

        if (cortes.Count == 0)
        {
            return;
        }

        const string sql = """
            INSERT INTO aho_corte_cuenta_ahorro (
                cuenta_ahorro_id,
                fecha_corte,
                periodo_contable_id,
                saldo_inicial,
                valor_ingresos,
                valor_egresos,
                numero_ingresos,
                numero_egresos,
                saldo_final,
                interes_por_pagar,
                tasa_vigente,
                fecha_ultima_transaccion,
                estado_operacion,
                estado_cuenta
            ) VALUES (
                @CuentaAhorroId,
                @FechaCorte,
                @PeriodoContableId,
                @SaldoInicial,
                @ValorIngresos,
                @ValorEgresos,
                @NumeroIngresos,
                @NumeroEgresos,
                @SaldoFinal,
                @InteresPorPagar,
                @TasaVigente,
                @FechaUltimaTransaccion,
                @EstadoOperacion,
                @EstadoCuenta
            )
            ON CONFLICT (cuenta_ahorro_id, fecha_corte) DO UPDATE SET
                periodo_contable_id = excluded.periodo_contable_id,
                saldo_inicial = excluded.saldo_inicial,
                valor_ingresos = excluded.valor_ingresos,
                valor_egresos = excluded.valor_egresos,
                numero_ingresos = excluded.numero_ingresos,
                numero_egresos = excluded.numero_egresos,
                saldo_final = excluded.saldo_final,
                interes_por_pagar = excluded.interes_por_pagar,
                tasa_vigente = excluded.tasa_vigente,
                fecha_ultima_transaccion = excluded.fecha_ultima_transaccion,
                estado_operacion = excluded.estado_operacion,
                estado_cuenta = excluded.estado_cuenta;
            """;

        var parametros = cortes.Select(static c => new
        {
            c.CuentaAhorroId,
            c.FechaCorte,
            c.PeriodoContableId,
            SaldoInicial = c.SaldoInicial.Centavos,
            ValorIngresos = c.ValorIngresos.Centavos,
            ValorEgresos = c.ValorEgresos.Centavos,
            c.NumeroIngresos,
            c.NumeroEgresos,
            SaldoFinal = c.SaldoFinal.Centavos,
            InteresPorPagar = c.InteresPorPagar.Centavos,
            TasaVigente = c.TasaVigenteMillonesimas,
            c.FechaUltimaTransaccion,
            c.EstadoOperacion,
            c.EstadoCuenta,
        });

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    private sealed class FilaCalculoCorte
    {
        public Guid CuentaAhorroId { get; init; }
        public long SaldoInicialCentavos { get; init; }
        public long ValorIngresosCentavos { get; init; }
        public long ValorEgresosCentavos { get; init; }
        public long NumeroIngresos { get; init; }
        public long NumeroEgresos { get; init; }
        public long InteresPorPagarCentavos { get; init; }
        public long TasaVigenteMillonesimas { get; init; }
        public DateOnly FechaUltimaTransaccion { get; init; }
        public string EstadoOperacion { get; init; } = string.Empty;
        public string EstadoCuenta { get; init; } = string.Empty;
    }
}
