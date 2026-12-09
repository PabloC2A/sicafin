using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>Repositorio Dapper sobre <c>con_saldo_contable</c> (<c>SCRUM-57</c>).</summary>
public sealed class SaldoContableRepositorio : ISaldoContableRepositorio
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<SaldoContable>> CalcularSaldosParaCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(periodo);

        var clavePeriodo = (periodo.Anio * 100) + periodo.Mes;

        const string sql = """
            SELECT pc.cuenta_contable_id AS CuentaContableId,
                   pc.naturaleza AS Naturaleza,
                   COALESCE((
                       SELECT SUM(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
                       FROM con_asiento_contable a
                       JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id
                       JOIN con_periodo_contable p2 ON p2.periodo_contable_id = a.periodo_contable_id
                       JOIN con_ejercicio e2 ON e2.ejercicio_id = p2.ejercicio_id
                       WHERE a.estado = 'APROBADO'
                         AND d.cuenta_contable_id = pc.cuenta_contable_id
                         AND (e2.anio * 100 + p2.mes) < @clavePeriodo
                         AND (substr(pc.codigo, 1, 1) NOT IN ('4', '5') OR (e2.anio = @anio AND a.tipo <> 'CIERRE'))
                   ), 0) AS SaldoInicialCentavos,
                   COALESCE((
                       SELECT SUM(d.debe)
                       FROM con_asiento_contable a
                       JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id
                       WHERE a.estado = 'APROBADO'
                         AND a.periodo_contable_id = @periodoContableId
                         AND d.cuenta_contable_id = pc.cuenta_contable_id
                         AND (substr(pc.codigo, 1, 1) NOT IN ('4', '5') OR a.tipo <> 'CIERRE')
                   ), 0) AS DebitosCentavos,
                   COALESCE((
                       SELECT SUM(d.haber)
                       FROM con_asiento_contable a
                       JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id
                       WHERE a.estado = 'APROBADO'
                         AND a.periodo_contable_id = @periodoContableId
                         AND d.cuenta_contable_id = pc.cuenta_contable_id
                         AND (substr(pc.codigo, 1, 1) NOT IN ('4', '5') OR a.tipo <> 'CIERRE')
                   ), 0) AS CreditosCentavos
            FROM con_plan_cuenta pc
            WHERE pc.movimiento = 1
            ORDER BY pc.codigo ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaCalculoSaldo>(
            new CommandDefinition(
                sql,
                new
                {
                    periodoContableId = periodo.PeriodoContableId,
                    anio = periodo.Anio,
                    clavePeriodo,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var resultado = new List<SaldoContable>();
        foreach (var fila in filas)
        {
            var saldo = SaldoContable.Crear(
                fila.CuentaContableId,
                periodo.PeriodoContableId,
                Dinero.DeCentavos(fila.SaldoInicialCentavos),
                Dinero.DeCentavos(fila.DebitosCentavos),
                Dinero.DeCentavos(fila.CreditosCentavos),
                fila.Naturaleza);

            if (saldo.EsFallo)
            {
                throw new InvalidOperationException(saldo.Error.Mensaje);
            }

            resultado.Add(saldo.Valor);
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task InsertarLote(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<SaldoContable> saldos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(saldos);

        if (saldos.Count == 0)
        {
            return;
        }

        const string sql = """
            INSERT INTO con_saldo_contable (
                cuenta_contable_id,
                periodo_contable_id,
                saldo_inicial,
                debitos,
                creditos,
                saldo_final
            ) VALUES (
                @CuentaContableId,
                @PeriodoContableId,
                @SaldoInicial,
                @Debitos,
                @Creditos,
                @SaldoFinal
            )
            ON CONFLICT (cuenta_contable_id, periodo_contable_id) DO UPDATE SET
                saldo_inicial = excluded.saldo_inicial,
                debitos = excluded.debitos,
                creditos = excluded.creditos,
                saldo_final = excluded.saldo_final;
            """;

        var parametros = saldos.Select(static s => new
        {
            s.CuentaContableId,
            s.PeriodoContableId,
            SaldoInicial = s.SaldoInicial.Centavos,
            Debitos = s.Debitos.Centavos,
            Creditos = s.Creditos.Centavos,
            SaldoFinal = s.SaldoFinal.Centavos,
        });

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(sql, parametros, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SaldoContable>> ListarPorPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT cuenta_contable_id AS CuentaContableId,
                   periodo_contable_id AS PeriodoContableId,
                   saldo_inicial AS SaldoInicialCentavos,
                   debitos AS DebitosCentavos,
                   creditos AS CreditosCentavos,
                   saldo_final AS SaldoFinalCentavos
            FROM con_saldo_contable
            WHERE periodo_contable_id = @periodoContableId
            ORDER BY cuenta_contable_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaSaldoGuardado>(
            new CommandDefinition(sql, new { periodoContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f =>
            {
                var r = SaldoContable.Rehidratar(
                    f.CuentaContableId,
                    f.PeriodoContableId,
                    Dinero.DeCentavos(f.SaldoInicialCentavos),
                    Dinero.DeCentavos(f.DebitosCentavos),
                    Dinero.DeCentavos(f.CreditosCentavos),
                    Dinero.DeCentavos(f.SaldoFinalCentavos));
                return r.EsExito ? r.Valor : throw new InvalidOperationException(r.Error.Mensaje);
            })
            .ToArray();
    }

    private sealed class FilaCalculoSaldo
    {
        public Guid CuentaContableId { get; init; }
        public string Naturaleza { get; init; } = string.Empty;
        public long SaldoInicialCentavos { get; init; }
        public long DebitosCentavos { get; init; }
        public long CreditosCentavos { get; init; }
    }

    private sealed class FilaSaldoGuardado
    {
        public Guid CuentaContableId { get; init; }
        public Guid PeriodoContableId { get; init; }
        public long SaldoInicialCentavos { get; init; }
        public long DebitosCentavos { get; init; }
        public long CreditosCentavos { get; init; }
        public long SaldoFinalCentavos { get; init; }
    }
}
