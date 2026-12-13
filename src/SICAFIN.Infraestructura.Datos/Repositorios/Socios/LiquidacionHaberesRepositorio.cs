using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Socios;

/// <summary>
/// Repositorio SQL directo con Dapper para el agregado <see cref="LiquidacionHaberes"/>
/// (<c>per_liquidacion_haberes</c>) y sus operaciones coordinadas sobre ahorro, intereses,
/// créditos y cargos de socio.
/// </summary>
public sealed class LiquidacionHaberesRepositorio : ILiquidacionHaberesRepositorio
{
    private const string ColumnasLiquidacion = """
        SELECT liquidacion_id AS LiquidacionId,
               socio_id AS SocioId,
               fecha_perdida_calidad AS FechaPerdidaCalidad,
               saldo_ahorro AS SaldoAhorroCentavos,
               interes_pendiente AS InteresPendienteCentavos,
               deudas_compensadas AS DeudasCompensadasCentavos,
               valor_neto AS ValorNetoCentavos,
               fecha_limite AS FechaLimite,
               fecha_pago AS FechaPagoTexto,
               transaccion_id AS TransaccionIdTexto
        FROM per_liquidacion_haberes
        """;

    private const string SqlObtenerPorId = $"{ColumnasLiquidacion}\r\nWHERE liquidacion_id = @liquidacionId\r\nLIMIT 1;";
    private const string SqlObtenerPorSocioId = $"{ColumnasLiquidacion}\r\nWHERE socio_id = @socioId\r\nLIMIT 1;";

    private const string SqlTieneBloqueoJudicial = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aho_bloqueo_ahorro
            WHERE cuenta_ahorro_id = @cuentaAhorroId
              AND tipo IN ('JUDICIAL', 'RETENCION_PLA')
              AND estado = 'VIGENTE'
              AND hasta IS NULL
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlRetencionGarantia = """
        SELECT COALESCE(SUM(valor), 0)
        FROM aho_bloqueo_ahorro
        WHERE cuenta_ahorro_id = @cuentaAhorroId
          AND tipo IN ('GARANTE', 'ENCAJE_CREDITO')
          AND estado = 'VIGENTE'
          AND hasta IS NULL;
        """;

    private const string SqlDeudaCreditos = """
        SELECT COALESCE(SUM(saldo_capital + interes_devengado), 0)
        FROM cre_credito
        WHERE socio_id = @socioId
          AND estado IN ('VIGENTE', 'CONCEDIDO');
        """;

    private const string SqlDevengosPendientes = """
        SELECT devengo_id AS DevengoId,
               interes AS InteresCentavos
        FROM aho_interes_ahorro_diario
        WHERE cuenta_ahorro_id = @cuentaAhorroId
          AND capitalizacion_id IS NULL
          AND fecha <= @fechaOperativa
        ORDER BY fecha ASC, devengo_id ASC;
        """;

    private const string SqlInteresAcumuladoCuenta = """
        SELECT COALESCE(interes_acumulado, 0)
        FROM aho_cuenta_ahorro
        WHERE cuenta_ahorro_id = @cuentaAhorroId
        LIMIT 1;
        """;

    private const string SqlTipoTransaccionPorCodigo = """
        SELECT tipo_id
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
          AND (codigo <> @compensacion OR (modulo = 'AHO' AND naturaleza = 'E' AND afecta_efectivo = 0))
        LIMIT 1;
        """;

    private const string SqlInsertarLiquidacion = """
        INSERT INTO per_liquidacion_haberes (
            liquidacion_id, socio_id, fecha_perdida_calidad, saldo_ahorro,
            interes_pendiente, deudas_compensadas, valor_neto,
            fecha_limite, fecha_pago, transaccion_id
        ) VALUES (
            @liquidacionId, @socioId, @fechaPerdidaCalidad, @saldoAhorro,
            @interesPendiente, @deudasCompensadas, @valorNeto,
            @fechaLimite, @fechaPago, @transaccionId
        );
        """;

    private const string SqlRegistrarPago = """
        UPDATE per_liquidacion_haberes
        SET fecha_pago = @fechaPago,
            transaccion_id = @transaccionId
        WHERE liquidacion_id = @liquidacionId;
        """;

    private const string SqlInsertarMovimientoAhorro = """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id, naturaleza,
            valor, saldo_resultante, fecha_valor, secuencia_movimiento, revierte_movimiento_id
        ) VALUES (
            @movimientoId, @transaccionId, @cuentaAhorroId, @componenteId, @naturaleza,
            @valor, @saldoResultante, @fechaValor, @secuenciaMovimiento, @revierteMovimientoId
        );
        """;

    private const string SqlActualizarSaldoComponente = """
        UPDATE aho_saldo_componente
        SET saldo = @saldo
        WHERE cuenta_ahorro_id = @cuentaAhorroId
          AND componente_id = @componenteId;
        """;

    private const string SqlInsertarSaldoComponente = """
        INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo)
        VALUES (@cuentaAhorroId, @componenteId, @saldo);
        """;

    private const string SqlObtenerCapitalizacionPeriodo = """
        SELECT capitalizacion_id
        FROM aho_capitalizacion_ahorro
        WHERE cuenta_ahorro_id = @cuentaAhorroId
          AND periodo = @periodo
        LIMIT 1;
        """;

    private const string SqlInsertarCapitalizacion = """
        INSERT INTO aho_capitalizacion_ahorro (
            capitalizacion_id, cuenta_ahorro_id, periodo, interes_total, movimiento_id
        ) VALUES (
            @capitalizacionId, @cuentaAhorroId, @periodo, @interesTotal, @movimientoId
        );
        """;

    private const string SqlActualizarCapitalizacion = """
        UPDATE aho_capitalizacion_ahorro
        SET interes_total = interes_total + @interesTotal,
            movimiento_id = @movimientoId
        WHERE capitalizacion_id = @capitalizacionId;
        """;

    private const string SqlMarcarDevengoCapitalizado = """
        UPDATE aho_interes_ahorro_diario
        SET capitalizacion_id = @capitalizacionId
        WHERE devengo_id = @devengoId;
        """;

    private const string SqlActualizarCuentaCapitalizada = """
        UPDATE aho_cuenta_ahorro
        SET saldo_contable = @saldoContable,
            interes_acumulado = 0,
            fecha_ultimo_movimiento = @fechaUltimoMovimiento,
            estado = @estado
        WHERE cuenta_ahorro_id = @cuentaAhorroId;
        """;

    private const string SqlActualizarCuentaCerrada = """
        UPDATE aho_cuenta_ahorro
        SET saldo_contable = @saldoContable,
            fecha_ultimo_movimiento = COALESCE(@fechaUltimoMovimiento, fecha_ultimo_movimiento),
            estado = @estado,
            fecha_cierre = @fechaCierre,
            causal_cierre = @causalCierre
        WHERE cuenta_ahorro_id = @cuentaAhorroId;
        """;

    private const string SqlListarCargosPendientes = """
        SELECT cargo_socio_id AS CargoSocioId,
               valor AS ValorCentavos,
               pagado AS PagadoCentavos
        FROM per_cargo_socio
        WHERE socio_id = @socioId
          AND estado = 'PENDIENTE'
        ORDER BY fecha ASC, cargo_socio_id ASC;
        """;

    private const string SqlActualizarCargoSocio = """
        UPDATE per_cargo_socio
        SET pagado = @pagado,
            estado = @estado
        WHERE cargo_socio_id = @cargoSocioId AND socio_id = @socio
          AND valor = @valor AND pagado = @anterior AND estado = 'PENDIENTE';
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public LiquidacionHaberesRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<LiquidacionHaberes?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid liquidacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaLiquidacion>(
            transaccion,
            SqlObtenerPorId,
            new { liquidacionId = liquidacionId.ToString("D", CultureInfo.InvariantCulture) },
            ct).ConfigureAwait(false);

        return fila is null ? null : MapearLiquidacion(fila);
    }

    /// <inheritdoc />
    public async Task<LiquidacionHaberes?> ObtenerPorSocioId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaLiquidacion>(
            transaccion,
            SqlObtenerPorSocioId,
            new { socioId = socioId.ToString("D", CultureInfo.InvariantCulture) },
            ct).ConfigureAwait(false);

        return fila is null ? null : MapearLiquidacion(fila);
    }

    /// <inheritdoc />
    public async Task<ContextoLiquidacionSocio> ObtenerContextoLiquidacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        Guid cuentaAhorroId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var socioTexto = socioId.ToString("D", CultureInfo.InvariantCulture);
        var cuentaTexto = cuentaAhorroId.ToString("D", CultureInfo.InvariantCulture);
        var fechaTexto = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var bloqueoJudicialEntero = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                SqlTieneBloqueoJudicial,
                new { cuentaAhorroId = cuentaTexto },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var retencionGarantiaCentavos = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                SqlRetencionGarantia,
                new { cuentaAhorroId = cuentaTexto },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var deudaCreditosCentavos = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                SqlDeudaCreditos,
                new { socioId = socioTexto },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var cargos = (await transaccion.Conexion.QueryAsync<FilaCargoPendiente>(
            new CommandDefinition(
                SqlListarCargosPendientes,
                new { socioId = socioTexto },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false))
            .Select(static fila => new CargoLiquidable(fila.CargoSocioId, fila.ValorCentavos, fila.PagadoCentavos))
            .ToArray();
        var deudaCargosCentavos = cargos.Sum(static cargo => cargo.ValorCentavos - cargo.PagadoCentavos);

        var devengos = (await transaccion.Conexion.QueryAsync<FilaDevengo>(
            new CommandDefinition(
                SqlDevengosPendientes,
                new { cuentaAhorroId = cuentaTexto, fechaOperativa = fechaTexto },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        long sumaDevengos = 0;
        var devengosIds = new List<Guid>(devengos.Length);
        foreach (var d in devengos)
        {
            sumaDevengos = checked(sumaDevengos + d.InteresCentavos);
            devengosIds.Add(d.DevengoId);
        }

        var interesAcumuladoCuenta = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                SqlInteresAcumuladoCuenta,
                new { cuentaAhorroId = cuentaTexto },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var interesPendiente = Math.Max(sumaDevengos, interesAcumuladoCuenta);

        return new ContextoLiquidacionSocio(
            TieneBloqueoJudicialVigente: bloqueoJudicialEntero == 1L,
            RetencionGarantiaVigente: Dinero.DeCentavos(retencionGarantiaCentavos),
            DeudaCreditos: Dinero.DeCentavos(deudaCreditosCentavos),
            DeudaCargosSocio: Dinero.DeCentavos(deudaCargosCentavos),
            InteresDevengadoPendiente: Dinero.DeCentavos(interesPendiente),
            DevengosPendientesIds: devengosIds.AsReadOnly(),
            CargosPendientes: Array.AsReadOnly(cargos));
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerTipoTransaccionIdPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var texto = await transaccion.Conexion.ExecuteScalarAsync<string?>(
            new CommandDefinition(
                SqlTipoTransaccionPorCodigo,
                new { codigo = codigo.Trim(), compensacion = TipoTransaccion.CompensacionCargos },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return Guid.TryParseExact(texto, "D", out var tipoId) ? tipoId : null;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        LiquidacionHaberes liquidacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(liquidacion);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarLiquidacion,
                new
                {
                    liquidacionId = liquidacion.LiquidacionId,
                    socioId = liquidacion.SocioId,
                    fechaPerdidaCalidad = liquidacion.FechaPerdidaCalidad,
                    saldoAhorro = liquidacion.SaldoAhorro,
                    interesPendiente = liquidacion.InteresPendiente,
                    deudasCompensadas = liquidacion.DeudasCompensadas,
                    valorNeto = liquidacion.ValorNeto,
                    fechaLimite = liquidacion.FechaLimite,
                    fechaPago = liquidacion.FechaPago?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    transaccionId = liquidacion.TransaccionId?.ToString("D", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RegistrarPago(
        ITransaccionUnidadDeTrabajo transaccion,
        LiquidacionHaberes liquidacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(liquidacion);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlRegistrarPago,
                new
                {
                    liquidacionId = liquidacion.LiquidacionId,
                    fechaPago = liquidacion.FechaPago?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    transaccionId = liquidacion.TransaccionId?.ToString("D", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RegistrarCapitalizacion(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        Guid capitalizacionId,
        string periodo,
        IReadOnlyList<Guid> devengoIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(movimiento);
        ArgumentNullException.ThrowIfNull(devengoIds);

        await InsertarMovimientoYActualizarSaldoComponenteAsync(transaccion, cuenta, movimiento, ct).ConfigureAwait(false);

        var cuentaTexto = cuenta.CuentaAhorroId.ToString("D", CultureInfo.InvariantCulture);
        var existenteTexto = await transaccion.Conexion.ExecuteScalarAsync<string?>(
            new CommandDefinition(
                SqlObtenerCapitalizacionPeriodo,
                new { cuentaAhorroId = cuentaTexto, periodo },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var capitalizacionEfectivaId = Guid.TryParseExact(existenteTexto, "D", out var idExistente)
            ? idExistente
            : capitalizacionId;

        if (existenteTexto is null)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarCapitalizacion,
                    new
                    {
                        capitalizacionId = capitalizacionEfectivaId,
                        cuentaAhorroId = cuenta.CuentaAhorroId,
                        periodo,
                        interesTotal = movimiento.Valor,
                        movimientoId = movimiento.MovimientoId,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
        else
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlActualizarCapitalizacion,
                    new
                    {
                        capitalizacionId = capitalizacionEfectivaId,
                        interesTotal = movimiento.Valor,
                        movimientoId = movimiento.MovimientoId,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        foreach (var devengoId in devengoIds)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlMarcarDevengoCapitalizado,
                    new
                    {
                        capitalizacionId = capitalizacionEfectivaId,
                        devengoId,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCuentaCapitalizada,
                new
                {
                    cuentaAhorroId = cuenta.CuentaAhorroId,
                    saldoContable = cuenta.SaldoContable,
                    fechaUltimoMovimiento = cuenta.FechaUltimoMovimiento?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = cuenta.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RegistrarDebitoYCierreCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro? movimientoDebito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);

        if (movimientoDebito is not null)
        {
            await InsertarMovimientoYActualizarSaldoComponenteAsync(transaccion, cuenta, movimientoDebito, ct)
                .ConfigureAwait(false);
        }

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCuentaCerrada,
                new
                {
                    cuentaAhorroId = cuenta.CuentaAhorroId,
                    saldoContable = cuenta.SaldoContable,
                    fechaUltimoMovimiento = cuenta.FechaUltimoMovimiento?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = cuenta.EstadoComoTexto(),
                    fechaCierre = cuenta.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    causalCierre = cuenta.CausalCierre,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Resultado> AplicarCompensacionCargosSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        IReadOnlyList<CargoLiquidable> cargos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(movimiento);

        if (movimiento.CuentaAhorroId != cuenta.CuentaAhorroId || movimiento.Naturaleza != "D" || !movimiento.Valor.EsPositivo)
        {
            return Error.Funcional("E-PER-LIQ-CARGO", "Se requiere un débito de la cuenta liquidada.");
        }

        ArgumentNullException.ThrowIfNull(cargos);
        var restante = movimiento.Valor.Centavos;
        foreach (var cargo in cargos)
        {
            if (restante <= 0)
            {
                break;
            }

            var pendiente = Math.Max(0L, cargo.ValorCentavos - cargo.PagadoCentavos);
            if (pendiente == 0)
            {
                continue;
            }

            var aplicado = Math.Min(restante, pendiente);
            var nuevoPagado = cargo.PagadoCentavos + aplicado;
            var nuevoEstado = nuevoPagado >= cargo.ValorCentavos ? "PAGADO" : "PENDIENTE";
            restante -= aplicado;

            var filas = await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlActualizarCargoSocio,
                    new
                    {
                        cargoSocioId = cargo.CargoSocioId,
                        socio = cuenta.SocioId,
                        valor = cargo.ValorCentavos,
                        anterior = cargo.PagadoCentavos,
                        pagado = nuevoPagado,
                        estado = nuevoEstado,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
            if (filas != 1)
            {
                return Error.Funcional("E-PER-LIQ-CARGO", "No se pudo imputar el cargo pendiente.");
            }
        }

        if (restante != 0)
        {
            return Error.Funcional("E-PER-LIQ-CARGO", "Los cargos pendientes no cubren el débito de compensación.");
        }

        await InsertarMovimientoYActualizarSaldoComponenteAsync(transaccion, cuenta, movimiento, ct).ConfigureAwait(false);
        var actualizadas = await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            """
            UPDATE aho_cuenta_ahorro
            SET saldo_contable = @saldo, fecha_ultimo_movimiento = @fecha
            WHERE cuenta_ahorro_id = @id AND saldo_contable = @anterior;
            """,
            new
            {
                saldo = cuenta.SaldoContable,
                fecha = movimiento.FechaValor,
                id = cuenta.CuentaAhorroId,
                anterior = cuenta.SaldoContable + movimiento.Valor,
            }, transaccion.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return actualizadas == 1 ? Resultado.Exito()
            : Error.Funcional("E-PER-LIQ-SALDO", "El saldo cambió antes de aplicar la compensación.");
    }

    private static async Task InsertarMovimientoYActualizarSaldoComponenteAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        CancellationToken ct)
    {
        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarMovimientoAhorro,
                new
                {
                    movimientoId = movimiento.MovimientoId,
                    transaccionId = movimiento.TransaccionId,
                    cuentaAhorroId = movimiento.CuentaAhorroId,
                    componenteId = movimiento.ComponenteId,
                    naturaleza = movimiento.Naturaleza,
                    valor = movimiento.Valor,
                    saldoResultante = movimiento.SaldoResultante,
                    fechaValor = movimiento.FechaValor,
                    secuenciaMovimiento = movimiento.SecuenciaMovimiento,
                    revierteMovimientoId = movimiento.RevierteMovimientoId?.ToString("D", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var saldoComponente = cuenta.SaldosComponentes
            .FirstOrDefault(s => s.ComponenteId == movimiento.ComponenteId)?.Saldo
            ?? movimiento.SaldoResultante;

        await GuardarSaldoComponenteAsync(transaccion, cuenta.CuentaAhorroId,
            movimiento.ComponenteId, saldoComponente, ct).ConfigureAwait(false);
    }

    private static async Task GuardarSaldoComponenteAsync(
        ITransaccionUnidadDeTrabajo transaccion, Guid cuentaAhorroId, Guid componenteId, Dinero saldo, CancellationToken ct)
    {
        var parametros = new { cuentaAhorroId, componenteId, saldo };
        var filas = await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(SqlActualizarSaldoComponente, parametros, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        if (filas == 0)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(SqlInsertarSaldoComponente, parametros, transaccion.Transaccion, cancellationToken: ct))
                .ConfigureAwait(false);
        }
    }

    private static LiquidacionHaberes MapearLiquidacion(FilaLiquidacion f)
    {
        DateOnly? fechaPago = string.IsNullOrWhiteSpace(f.FechaPagoTexto)
            ? null
            : DateOnly.ParseExact(f.FechaPagoTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        Guid? transaccionId = Guid.TryParseExact(f.TransaccionIdTexto, "D", out var tid) ? tid : null;

        return LiquidacionHaberes.Reconstruir(
            f.LiquidacionId,
            f.SocioId,
            f.FechaPerdidaCalidad,
            Dinero.DeCentavos(f.SaldoAhorroCentavos),
            Dinero.DeCentavos(f.InteresPendienteCentavos),
            Dinero.DeCentavos(f.DeudasCompensadasCentavos),
            Dinero.DeCentavos(f.ValorNetoCentavos),
            f.FechaLimite,
            fechaPago,
            transaccionId);
    }

    private sealed class FilaLiquidacion
    {
        public Guid LiquidacionId { get; init; }
        public Guid SocioId { get; init; }
        public DateOnly FechaPerdidaCalidad { get; init; }
        public long SaldoAhorroCentavos { get; init; }
        public long InteresPendienteCentavos { get; init; }
        public long DeudasCompensadasCentavos { get; init; }
        public long ValorNetoCentavos { get; init; }
        public DateOnly FechaLimite { get; init; }
        public string? FechaPagoTexto { get; init; }
        public string? TransaccionIdTexto { get; init; }
    }

    private sealed class FilaDevengo
    {
        public Guid DevengoId { get; init; }
        public long InteresCentavos { get; init; }
    }

    private sealed class FilaCargoPendiente
    {
        public Guid CargoSocioId { get; init; }
        public long ValorCentavos { get; init; }
        public long PagadoCentavos { get; init; }
    }
}
