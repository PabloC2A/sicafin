using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;

/// <summary>
/// Repositorio Dapper del agregado <see cref="CierreEjercicio"/> y sus detalles
/// (<c>con_cierre_ejercicio</c>, <c>con_reserva_legal</c>, <c>con_distribucion_excedente</c>,
/// <c>con_excedente_socio</c>).
/// </summary>
public sealed class CierreEjercicioRepositorio : ICierreEjercicioRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public CierreEjercicioRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<CierreEjercicio?> ObtenerPorEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlCierre = """
            SELECT cierre_id AS CierreId,
                   ejercicio_id AS EjercicioId,
                   resultado AS ResultadoCentavos,
                   excedente_socios AS ExcedenteSociosCentavos,
                   utilidad_terceros AS UtilidadTercerosCentavos,
                   es_excedente AS EsExcedente,
                   resolucion_asamblea_id AS ResolucionAsambleaId,
                   auditoria_control_id AS AuditoriaControlId
            FROM con_cierre_ejercicio
            WHERE ejercicio_id = @ejercicioId
            LIMIT 1;
            """;

        var filaCierre = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCierre>(
            new CommandDefinition(sqlCierre, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        if (filaCierre is null)
        {
            return null;
        }

        const string sqlReserva = """
            SELECT reserva_id AS ReservaId,
                   cierre_id AS CierreId,
                   pct_excedente AS PctExcedenteMillonesimas,
                   valor AS ValorCentavos,
                   origen AS Origen,
                   asiento_id AS AsientoId
            FROM con_reserva_legal
            WHERE cierre_id = @cierreId
            LIMIT 1;
            """;

        var filaReserva = await tx.Conexion.QuerySingleOrDefaultAsync<FilaReserva>(
            new CommandDefinition(sqlReserva, new { cierreId = filaCierre.CierreId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        ReservaLegal? reserva = null;
        if (filaReserva is not null)
        {
            var origen = CierreEjercicio.ParsearOrigenReserva(filaReserva.Origen);
            if (origen.EsFallo)
            {
                throw new InvalidOperationException(origen.Error.Mensaje);
            }

            reserva = new ReservaLegal(
                filaReserva.ReservaId,
                filaReserva.CierreId,
                Tasa.DeMillonesimas(filaReserva.PctExcedenteMillonesimas),
                Dinero.DeCentavos(filaReserva.ValorCentavos),
                origen.Valor,
                filaReserva.AsientoId);
        }

        const string sqlDistribucion = """
            SELECT distribucion_id AS DistribucionId,
                   cierre_id AS CierreId,
                   monto AS MontoCentavos,
                   base AS Base,
                   resolucion_id AS ResolucionId
            FROM con_distribucion_excedente
            WHERE cierre_id = @cierreId
            LIMIT 1;
            """;

        var filaDist = await tx.Conexion.QuerySingleOrDefaultAsync<FilaDistribucion>(
            new CommandDefinition(sqlDistribucion, new { cierreId = filaCierre.CierreId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        DistribucionExcedente? distribucion = null;
        if (filaDist is not null)
        {
            var baseReparto = CierreEjercicio.ParsearBaseReparto(filaDist.Base);
            if (baseReparto.EsFallo)
            {
                throw new InvalidOperationException(baseReparto.Error.Mensaje);
            }

            const string sqlSocios = """
                SELECT distribucion_id AS DistribucionId,
                       socio_id AS SocioId,
                       base_socio AS BaseSocioCentavos,
                       valor AS ValorCentavos,
                       transaccion_id AS TransaccionId
                FROM con_excedente_socio
                WHERE distribucion_id = @distribucionId
                ORDER BY socio_id ASC;
                """;

            var filasSocios = await tx.Conexion.QueryAsync<FilaExcedenteSocio>(
                new CommandDefinition(sqlSocios, new { distribucionId = filaDist.DistribucionId }, tx.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);

            var detalle = filasSocios.Select(static s => new ExcedenteSocio(
                s.DistribucionId,
                s.SocioId,
                Dinero.DeCentavos(s.BaseSocioCentavos),
                Dinero.DeCentavos(s.ValorCentavos),
                s.TransaccionId)).ToArray();

            distribucion = new DistribucionExcedente(
                filaDist.DistribucionId,
                filaDist.CierreId,
                Dinero.DeCentavos(filaDist.MontoCentavos),
                baseReparto.Valor,
                filaDist.ResolucionId,
                detalle);
        }

        var cierre = CierreEjercicio.Rehidratar(
            filaCierre.CierreId,
            filaCierre.EjercicioId,
            Dinero.DeCentavos(filaCierre.ResultadoCentavos),
            Dinero.DeCentavos(filaCierre.ExcedenteSociosCentavos),
            Dinero.DeCentavos(filaCierre.UtilidadTercerosCentavos),
            filaCierre.EsExcedente != 0,
            filaCierre.ResolucionAsambleaId,
            filaCierre.AuditoriaControlId,
            reserva,
            distribucion);

        return cierre.EsExito
            ? cierre.Valor
            : throw new InvalidOperationException(cierre.Error.Mensaje);
    }

    /// <inheritdoc />
    public async Task<int> ContarBorradoresEnEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COUNT(*)
            FROM con_asiento_contable a
            JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
            WHERE p.ejercicio_id = @ejercicioId
              AND a.estado = 'BORRADOR';
            """;

        var cantidad = await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return checked((int)cantidad);
    }

    /// <inheritdoc />
    public async Task<ResumenResultadosEjercicio> CalcularResultadosEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlCuentas = """
            SELECT pc.cuenta_contable_id AS CuentaContableId,
                   pc.codigo AS Codigo,
                   pc.naturaleza AS Naturaleza,
                   SUM(CASE
                       WHEN substr(pc.codigo, 1, 1) = '5' THEN d.haber - d.debe
                       ELSE d.debe - d.haber
                   END) AS SaldoCentavos
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            WHERE p.ejercicio_id = @ejercicioId
              AND a.estado = 'APROBADO'
              AND a.tipo <> 'CIERRE'
              AND substr(pc.codigo, 1, 1) IN ('4', '5')
            GROUP BY pc.cuenta_contable_id, pc.codigo, pc.naturaleza
            HAVING SaldoCentavos <> 0
            ORDER BY pc.codigo ASC;
            """;

        var filasCuentas = await tx.Conexion.QueryAsync<FilaCuentaResultado>(
            new CommandDefinition(sqlCuentas, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        const string sqlSeparacion = """
            SELECT COALESCE(SUM(CASE WHEN COALESCE(d.socio_id, t.socio_id) IS NOT NULL THEN d.haber - d.debe ELSE 0 END), 0) AS ExcedenteSociosCentavos,
                   COALESCE(SUM(CASE WHEN COALESCE(d.socio_id, t.socio_id) IS NULL THEN d.haber - d.debe ELSE 0 END), 0) AS UtilidadTercerosCentavos
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            LEFT JOIN tes_transaccion t ON t.asiento_id = a.asiento_id
            WHERE p.ejercicio_id = @ejercicioId
              AND a.estado = 'APROBADO'
              AND a.tipo <> 'CIERRE'
              AND substr(pc.codigo, 1, 1) IN ('4', '5');
            """;

        var separacion = await tx.Conexion.QuerySingleAsync<FilaSeparacionResultado>(
            new CommandDefinition(sqlSeparacion, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var cuentas = filasCuentas.Select(static c => new SaldoCuentaResultado(
            c.CuentaContableId,
            c.Codigo,
            c.Naturaleza,
            Dinero.DeCentavos(c.SaldoCentavos))).ToArray();

        return new ResumenResultadosEjercicio(
            cuentas,
            Dinero.DeCentavos(separacion.ExcedenteSociosCentavos),
            Dinero.DeCentavos(separacion.UtilidadTercerosCentavos));
    }

    /// <inheritdoc />
    public async Task<CuentasPatrimonialesCierre?> ObtenerCuentasPatrimonialesCierre(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCierre,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cuenta_contable_id AS CuentaContableId,
                   codigo AS Codigo
            FROM con_plan_cuenta
            WHERE movimiento = 1
              AND codigo IN ('330105', '3304', '3603', '3601')
              AND vigente_desde <= @fechaCierre
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fechaCierre);
            """;

        var filas = (await tx.Conexion.QueryAsync<FilaCuentaCodigo>(
            new CommandDefinition(sql, new { fechaCierre }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false)).ToDictionary(static f => f.Codigo, static f => f.CuentaContableId, StringComparer.Ordinal);

        if (!filas.TryGetValue("330105", out var cuentaReserva) && !filas.TryGetValue("3304", out cuentaReserva))
        {
            return null;
        }

        if (!filas.TryGetValue("3603", out var cuentaResultado) || !filas.TryGetValue("3601", out var cuentaAcumulada))
        {
            return null;
        }

        return new CuentasPatrimonialesCierre(cuentaReserva, cuentaResultado, cuentaAcumulada);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BaseSocioExcedente>> CalcularBasesSocios(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        int anio,
        BaseRepartoExcedente baseReparto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        if (baseReparto == BaseRepartoExcedente.AhorroPromedio)
        {
            const string sqlAhorro = """
                SELECT s.socio_id AS SocioId,
                       COALESCE(
                           (SELECT CAST(ROUND(AVG(c.saldo_final)) AS INTEGER)
                            FROM aho_corte_cuenta_ahorro c
                            JOIN aho_cuenta_ahorro ca2 ON ca2.cuenta_ahorro_id = c.cuenta_ahorro_id
                            JOIN con_periodo_contable p ON p.periodo_contable_id = c.periodo_contable_id
                            WHERE ca2.socio_id = s.socio_id
                              AND p.ejercicio_id = @ejercicioId),
                           NULLIF(COALESCE(SUM(ca.saldo_promedio_mes), 0), 0),
                           COALESCE(SUM(ca.saldo_contable), 0),
                           0
                       ) AS BaseCentavos
                FROM per_socio s
                LEFT JOIN aho_cuenta_ahorro ca ON ca.socio_id = s.socio_id
                WHERE s.estado = 'ACTIVO'
                GROUP BY s.socio_id
                ORDER BY s.socio_id ASC;
                """;

            var filas = await tx.Conexion.QueryAsync<FilaBaseSocio>(
                new CommandDefinition(sqlAhorro, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);

            return [.. filas.Select(static f => new BaseSocioExcedente(f.SocioId, Dinero.DeCentavos(Math.Max(0, f.BaseCentavos))))];
        }

        const string sqlInteresesPagos = """
            SELECT cr.socio_id AS SocioId,
                   COALESCE(SUM(pd.valor), 0) AS BaseCentavos
            FROM cre_pago_detalle pd
            JOIN cre_pago_credito pg ON pg.pago_id = pd.pago_id
            JOIN cre_credito cr ON cr.credito_id = pg.credito_id
            JOIN tes_transaccion t ON t.transaccion_id = pg.transaccion_id
            JOIN per_socio s ON s.socio_id = cr.socio_id
            WHERE s.estado = 'ACTIVO'
              AND t.estado = 'V'
              AND pd.componente = 'INTERES'
              AND CAST(strftime('%Y', t.fecha_contable) AS INTEGER) = @anio
            GROUP BY cr.socio_id
            HAVING BaseCentavos > 0
            ORDER BY cr.socio_id ASC;
            """;

        var filasPagos = (await tx.Conexion.QueryAsync<FilaBaseSocio>(
            new CommandDefinition(sqlInteresesPagos, new { anio }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false)).ToArray();

        if (filasPagos.Length > 0)
        {
            return [.. filasPagos.Select(static f => new BaseSocioExcedente(f.SocioId, Dinero.DeCentavos(Math.Max(0, f.BaseCentavos))))];
        }

        const string sqlInteresesContables = """
            SELECT COALESCE(d.socio_id, t.socio_id) AS SocioId,
                   COALESCE(SUM(d.haber - d.debe), 0) AS BaseCentavos
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
            LEFT JOIN tes_transaccion t ON t.asiento_id = a.asiento_id
            JOIN per_socio s ON s.socio_id = COALESCE(d.socio_id, t.socio_id)
            WHERE p.ejercicio_id = @ejercicioId
              AND a.estado = 'APROBADO'
              AND a.tipo <> 'CIERRE'
              AND pc.codigo LIKE '5104%'
              AND s.estado = 'ACTIVO'
            GROUP BY COALESCE(d.socio_id, t.socio_id)
            HAVING BaseCentavos > 0
            ORDER BY SocioId ASC;
            """;

        var filasContables = await tx.Conexion.QueryAsync<FilaBaseSocio>(
            new CommandDefinition(sqlInteresesContables, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return [.. filasContables.Select(static f => new BaseSocioExcedente(f.SocioId, Dinero.DeCentavos(Math.Max(0, f.BaseCentavos))))];
    }

    /// <inheritdoc />
    public async Task<bool> ResolucionAsambleaExiste(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT 1
            FROM gob_resolucion_organo
            WHERE resolucion_id = @resolucionId
            LIMIT 1;
            """;

        var existe = await tx.Conexion.QuerySingleOrDefaultAsync<int?>(
            new CommandDefinition(sql, new { resolucionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return existe.HasValue;
    }

    /// <inheritdoc />
    public async Task<bool> AuditoriaControlExiste(
        ITransaccionUnidadDeTrabajo tx,
        Guid auditoriaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT 1
            FROM aud_auditoria
            WHERE auditoria_id = @auditoriaId
            LIMIT 1;
            """;

        var existe = await tx.Conexion.QuerySingleOrDefaultAsync<int?>(
            new CommandDefinition(sql, new { auditoriaId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return existe.HasValue;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        CierreEjercicio cierre,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(cierre);

        const string sqlCierre = """
            INSERT INTO con_cierre_ejercicio (
                cierre_id,
                ejercicio_id,
                resultado,
                excedente_socios,
                utilidad_terceros,
                es_excedente,
                resolucion_asamblea_id,
                auditoria_control_id,
                autorizacion_id
            ) VALUES (
                @CierreId,
                @EjercicioId,
                @Resultado,
                @ExcedenteSocios,
                @UtilidadTerceros,
                @EsExcedente,
                @ResolucionAsambleaId,
                @AuditoriaControlId,
                @AutorizacionId
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlCierre,
                new
                {
                    cierre.CierreId,
                    cierre.EjercicioId,
                    Resultado = cierre.Resultado.Centavos,
                    ExcedenteSocios = cierre.ExcedenteSocios.Centavos,
                    UtilidadTerceros = cierre.UtilidadTerceros.Centavos,
                    EsExcedente = cierre.EsExcedente ? 1 : 0,
                    cierre.ResolucionAsambleaId,
                    cierre.AuditoriaControlId,
                    AutorizacionId = cierre.AutorizacionId?.ToString("D"),
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (cierre.ReservaLegal is { } reserva)
        {
            const string sqlReserva = """
                INSERT INTO con_reserva_legal (
                    reserva_id,
                    cierre_id,
                    pct_excedente,
                    valor,
                    origen,
                    asiento_id
                ) VALUES (
                    @ReservaId,
                    @CierreId,
                    @PctExcedente,
                    @Valor,
                    @Origen,
                    @AsientoId
                );
                """;

            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlReserva,
                    new
                    {
                        reserva.ReservaId,
                        reserva.CierreId,
                        PctExcedente = reserva.PctExcedente.Millonesimas,
                        Valor = reserva.Valor.Centavos,
                        Origen = reserva.OrigenSqlite,
                        reserva.AsientoId,
                    },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        if (cierre.DistribucionExcedente is { } dist)
        {
            const string sqlDistribucion = """
                INSERT INTO con_distribucion_excedente (
                    distribucion_id,
                    cierre_id,
                    monto,
                    base,
                    resolucion_id
                ) VALUES (
                    @DistribucionId,
                    @CierreId,
                    @Monto,
                    @Base,
                    @ResolucionId
                );
                """;

            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlDistribucion,
                    new
                    {
                        dist.DistribucionId,
                        dist.CierreId,
                        Monto = dist.Monto.Centavos,
                        Base = dist.BaseSqlite,
                        dist.ResolucionId,
                    },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);

            if (dist.DetalleSocios.Count > 0)
            {
                const string sqlSocio = """
                    INSERT INTO con_excedente_socio (
                        distribucion_id,
                        socio_id,
                        base_socio,
                        valor,
                        transaccion_id
                    ) VALUES (
                        @DistribucionId,
                        @SocioId,
                        @BaseSocio,
                        @Valor,
                        @TransaccionId
                    );
                    """;

                var parametrosSocios = dist.DetalleSocios.Select(static s => new
                {
                    s.DistribucionId,
                    s.SocioId,
                    BaseSocio = s.BaseSocio.Centavos,
                    Valor = s.Valor.Centavos,
                    s.TransaccionId,
                });

                await tx.Conexion.ExecuteAsync(
                    new CommandDefinition(sqlSocio, parametrosSocios, tx.Transaccion, cancellationToken: ct))
                    .ConfigureAwait(false);
            }
        }
    }

    private sealed class FilaCierre
    {
        public Guid CierreId { get; init; }
        public Guid EjercicioId { get; init; }
        public long ResultadoCentavos { get; init; }
        public long ExcedenteSociosCentavos { get; init; }
        public long UtilidadTercerosCentavos { get; init; }
        public long EsExcedente { get; init; }
        public Guid? ResolucionAsambleaId { get; init; }
        public Guid? AuditoriaControlId { get; init; }
    }

    private sealed class FilaReserva
    {
        public Guid ReservaId { get; init; }
        public Guid CierreId { get; init; }
        public long PctExcedenteMillonesimas { get; init; }
        public long ValorCentavos { get; init; }
        public string Origen { get; init; } = string.Empty;
        public Guid AsientoId { get; init; }
    }

    private sealed class FilaDistribucion
    {
        public Guid DistribucionId { get; init; }
        public Guid CierreId { get; init; }
        public long MontoCentavos { get; init; }
        public string Base { get; init; } = string.Empty;
        public Guid? ResolucionId { get; init; }
    }

    private sealed class FilaExcedenteSocio
    {
        public Guid DistribucionId { get; init; }
        public Guid SocioId { get; init; }
        public long BaseSocioCentavos { get; init; }
        public long ValorCentavos { get; init; }
        public Guid? TransaccionId { get; init; }
    }

    private sealed class FilaCuentaResultado
    {
        public Guid CuentaContableId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public long SaldoCentavos { get; init; }
    }

    private sealed class FilaSeparacionResultado
    {
        public long ExcedenteSociosCentavos { get; init; }
        public long UtilidadTercerosCentavos { get; init; }
    }

    private sealed class FilaCuentaCodigo
    {
        public Guid CuentaContableId { get; init; }
        public string Codigo { get; init; } = string.Empty;
    }

    private sealed class FilaBaseSocio
    {
        public Guid SocioId { get; init; }
        public long BaseCentavos { get; init; }
    }
}
