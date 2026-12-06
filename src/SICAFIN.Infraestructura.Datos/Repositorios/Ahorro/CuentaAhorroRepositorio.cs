using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProductosYAhorro;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;

/// <summary>
/// Repositorio SQL directo con Dapper para el agregado <see cref="CuentaAhorro"/>
/// (<c>aho_cuenta_ahorro</c>, <c>aho_saldo_componente</c>, <c>aho_movimiento_ahorro</c>;
/// <c>SCRUM-42</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CuentaAhorroRepositorio : ICuentaAhorroRepositorio
{
    private const string ColumnasCuenta = """
        SELECT c.cuenta_ahorro_id AS CuentaAhorroId,
               c.socio_id AS SocioId,
               c.numero_cuenta AS NumeroCuenta,
               c.tipo_cuenta AS TipoCuenta,
               c.tipo_deposito AS TipoDeposito,
               c.fecha_apertura AS FechaApertura,
               c.saldo_contable AS SaldoContableCentavos,
               c.saldo_bloqueado AS SaldoBloqueadoCentavos,
               c.interes_acumulado AS InteresAcumuladoCentavos,
               c.saldo_promedio_mes AS SaldoPromedioMesCentavos,
               c.fecha_ultimo_movimiento AS FechaUltimoMovimientoTexto,
               c.estado AS EstadoTexto,
               c.fecha_cierre AS FechaCierreTexto,
               c.causal_cierre AS CausalCierre
        FROM aho_cuenta_ahorro c
        """;

    private const string SqlObtenerPorId = $"{ColumnasCuenta}\r\nWHERE c.cuenta_ahorro_id = @cuentaAhorroId\r\nLIMIT 1;";
    private const string SqlObtenerPorSocioId = $"{ColumnasCuenta}\r\nWHERE c.socio_id = @socioId\r\nLIMIT 1;";
    private const string SqlObtenerPorNumeroCuenta = $"{ColumnasCuenta}\r\nWHERE c.numero_cuenta = @numeroCuenta\r\nLIMIT 1;";

    private const string SqlObtenerResumenParaDeposito = """
        SELECT c.cuenta_ahorro_id AS CuentaAhorroId,
               c.numero_cuenta AS NumeroCuenta,
               c.socio_id AS SocioId,
               s.persona_id AS PersonaId,
               s.estado AS EstadoSocio,
               p.identificacion AS IdentificacionTitular,
               CASE
                   WHEN p.tipo_persona = 'J' AND p.razon_social IS NOT NULL THEN p.razon_social
                   ELSE trim(p.nombres || ' ' || COALESCE(p.apellidos, ''))
               END AS NombreTitular,
               c.estado AS EstadoCuenta,
               c.saldo_contable AS SaldoContableCentavos,
               c.saldo_bloqueado AS SaldoBloqueadoCentavos
        FROM aho_cuenta_ahorro c
        JOIN per_socio s ON s.socio_id = c.socio_id
        JOIN per_persona p ON p.persona_id = s.persona_id
        WHERE (@cuentaAhorroId IS NOT NULL AND c.cuenta_ahorro_id = @cuentaAhorroId)
           OR (@cuentaAhorroId IS NULL AND c.numero_cuenta = @numeroCuenta)
        LIMIT 1;
        """;

    private const string SqlActualizarSaldoComponente = """
        UPDATE aho_saldo_componente
        SET saldo = @saldo
        WHERE cuenta_ahorro_id = @cuentaAhorroId
          AND componente_id = @componenteId;
        """;

    private const string SqlActualizarCuentaTrasDeposito = """
        UPDATE aho_cuenta_ahorro
        SET saldo_contable = @saldoContable,
            fecha_ultimo_movimiento = @fechaUltimoMovimiento,
            estado = @estado
        WHERE cuenta_ahorro_id = @cuentaAhorroId;
        """;

    private const string SqlSaldosComponentes = """
        SELECT sc.cuenta_ahorro_id AS CuentaAhorroId,
               sc.componente_id AS ComponenteId,
               sc.saldo AS SaldoCentavos,
               ca.producto_id AS ProductoId
        FROM aho_saldo_componente sc
        JOIN aho_componente_ahorro ca ON ca.componente_id = sc.componente_id
        WHERE sc.cuenta_ahorro_id = @cuentaAhorroId
        ORDER BY sc.componente_id ASC;
        """;

    private const string SqlMaxSecuenciaMovimiento = """
        SELECT COALESCE(MAX(secuencia_movimiento), 0)
        FROM aho_movimiento_ahorro
        WHERE cuenta_ahorro_id = @cuentaAhorroId;
        """;

    private const string SqlObtenerProductoAhorroVigente = """
        SELECT p.producto_id AS ProductoId,
               p.tipo AS Tipo,
               p.codigo AS Codigo,
               p.nombre AS Nombre,
               p.estado AS Estado,
               p.monto_minimo_apertura AS MontoMinimoAperturaCentavos,
               p.resolucion_id AS ResolucionId,
               p.evaluacion_riesgo_id AS EvaluacionRiesgoId,
               p.vigente_desde AS VigenteDesde,
               p.vigente_hasta AS VigenteHastaTexto,
               e.riesgos_identificados AS RiesgosIdentificados,
               e.nivel_riesgo AS NivelRiesgo,
               e.controles AS Controles,
               e.fecha AS FechaEvaluacion,
               e.resolucion_id AS EvaluacionResolucionId,
               ca.componente_id AS ComponenteId,
               ca.codigo AS ComponenteCodigo,
               ca.activo AS ComponenteActivo,
               ca.retirable AS ComponenteRetirable,
               ca.saldo_minimo AS SaldoMinimoCentavos,
               ca.aporte_periodico AS AportePeriodicoCentavos,
               ca.periodicidad AS Periodicidad,
               ca.resolucion_id AS ComponenteResolucionId
        FROM cmp_producto_financiero p
        JOIN aho_componente_ahorro ca ON ca.producto_id = p.producto_id
        LEFT JOIN pla_evaluacion_riesgo_producto e ON e.evaluacion_riesgo_id = p.evaluacion_riesgo_id
        WHERE p.tipo = 'AHORRO'
          AND p.estado = 'ACTIVO'
          AND p.vigente_desde <= @fechaOperativa
          AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= @fechaOperativa)
          AND ca.activo = 1
        ORDER BY p.vigente_desde DESC, p.rowid DESC
        LIMIT 1;
        """;

    private const string SqlListarTasasComponente = """
        SELECT tasa_id AS TasaId,
               componente_id AS ComponenteId,
               tasa_nominal_anual AS TasaNominalAnualMillonesimas,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHastaTexto,
               resolucion_id AS ResolucionId
        FROM aho_tasa_ahorro
        WHERE componente_id = @componenteId
        ORDER BY vigente_desde ASC;
        """;

    private const string SqlMaxRowIdCuenta = "SELECT COALESCE(MAX(rowid), 0) + 1 FROM aho_cuenta_ahorro;";

    private const string SqlExisteNumeroCuenta = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aho_cuenta_ahorro
            WHERE numero_cuenta = @numeroCuenta
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlObtenerTipoDepositoAhorro = """
        SELECT tipo_id
        FROM tes_tipo_transaccion
        WHERE codigo = 'DEP_AHO'
        LIMIT 1;
        """;

    private const string SqlObtenerTurnoAbierto = """
        SELECT turno_id AS TurnoId,
               caja_id AS CajaId,
               cajero_id AS CajeroId,
               fecha AS Fecha
        FROM tes_turno_caja
        WHERE turno_id = @turnoId
          AND estado = 'ABIERTO'
        LIMIT 1;
        """;

    private const string SqlObtenerContextoCaptaciones = """
        SELECT COUNT(CASE WHEN saldo_contable > 0 THEN 1 END) AS SociosConSaldo,
               COALESCE(SUM(saldo_contable), 0) AS TotalDepositosCentavos
        FROM aho_cuenta_ahorro
        WHERE estado <> 'CANCELADA';
        """;

    private const string SqlObtenerAcumuladosEfectivoPersona = """
        SELECT COALESCE(SUM(CASE
                   WHEN t.fecha_contable >= @desdeVentana AND t.fecha_contable <= @fechaOperativa
                   THEN t.valor
                   ELSE 0
               END), 0) AS AcumuladoVentanaCentavos,
               COALESCE(SUM(CASE
                   WHEN t.fecha_contable >= @inicioMes AND t.fecha_contable <= @fechaOperativa
                   THEN t.valor
                   ELSE 0
               END), 0) AS AcumuladoMesCentavos
        FROM tes_transaccion t
        JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
        LEFT JOIN per_socio s ON s.socio_id = t.socio_id
        WHERE t.estado = 'V'
          AND tt.afecta_efectivo = 1
          AND s.persona_id = @personaId
          AND t.fecha_contable >= @desdeConsulta
          AND t.fecha_contable <= @fechaOperativa;
        """;

    private const string SqlInsertarCuenta = """
        INSERT INTO aho_cuenta_ahorro (
            cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
            fecha_apertura, saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes,
            fecha_ultimo_movimiento, estado, fecha_cierre, causal_cierre
        ) VALUES (
            @cuentaAhorroId, @socioId, @numeroCuenta, @tipoCuenta, @tipoDeposito,
            @fechaApertura, @saldoContable, @saldoBloqueado, @interesAcumulado, @saldoPromedioMes,
            @fechaUltimoMovimiento, @estado, @fechaCierre, @causalCierre
        );
        """;

    private const string SqlInsertarMovimiento = """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id, naturaleza,
            valor, saldo_resultante, fecha_valor, secuencia_movimiento, revierte_movimiento_id
        ) VALUES (
            @movimientoId, @transaccionId, @cuentaAhorroId, @componenteId, @naturaleza,
            @valor, @saldoResultante, @fechaValor, @secuenciaMovimiento, @revierteMovimientoId
        );
        """;

    private const string SqlInsertarSaldoComponente = """
        INSERT INTO aho_saldo_componente (
            cuenta_ahorro_id, componente_id, saldo
        ) VALUES (
            @cuentaAhorroId, @componenteId, @saldo
        );
        """;

    private const string SqlIncrementarSaldoSistemaTurno = """
        UPDATE tes_turno_caja
        SET saldo_sistema = saldo_sistema + @monto
        WHERE turno_id = @turnoId
          AND estado = 'ABIERTO';
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public CuentaAhorroRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<CuentaAhorro?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCuenta>(
            transaccion,
            SqlObtenerPorId,
            new { cuentaAhorroId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<CuentaAhorro?> ObtenerPorSocioId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCuenta>(
            transaccion,
            SqlObtenerPorSocioId,
            new { socioId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ProductoAhorroVigenteContexto?> ObtenerProductoAhorroVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaProductoVigente>(
            transaccion,
            SqlObtenerProductoAhorroVigente,
            new { fechaOperativa },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        EvaluacionRiesgoProducto? evaluacion = null;
        if (fila.EvaluacionRiesgoId is { } evalId
            && fila.RiesgosIdentificados is not null
            && fila.NivelRiesgo is not null
            && fila.Controles is not null
            && fila.FechaEvaluacion is { } fechaEval)
        {
            evaluacion = EvaluacionRiesgoProducto.Rehidratar(
                evalId,
                fila.ProductoId,
                fila.RiesgosIdentificados,
                fila.NivelRiesgo,
                fila.Controles,
                fechaEval,
                fila.EvaluacionResolucionId);
        }

        DateOnly? vigenteHasta = string.IsNullOrWhiteSpace(fila.VigenteHastaTexto)
            ? null
            : DateOnly.ParseExact(fila.VigenteHastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var producto = ProductoFinanciero.Rehidratar(
            fila.ProductoId,
            fila.Tipo,
            fila.Codigo,
            fila.Nombre,
            fila.Estado,
            fila.MontoMinimoAperturaCentavos,
            fila.ResolucionId,
            fila.EvaluacionRiesgoId,
            evaluacion,
            fila.VigenteDesde,
            vigenteHasta);

        var filasTasas = await ConsultaSql.ConsultarEnTransaccion<FilaTasa>(
            transaccion,
            SqlListarTasasComponente,
            new { componenteId = fila.ComponenteId },
            ct).ConfigureAwait(false);

        var tasas = filasTasas.Select(t => TasaAhorro.Rehidratar(
            t.TasaId,
            t.ComponenteId,
            t.TasaNominalAnualMillonesimas,
            t.VigenteDesde,
            string.IsNullOrWhiteSpace(t.VigenteHastaTexto)
                ? null
                : DateOnly.ParseExact(t.VigenteHastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            t.ResolucionId));

        var componente = ComponenteAhorro.Rehidratar(
            fila.ComponenteId,
            fila.ProductoId,
            fila.ComponenteCodigo,
            fila.ComponenteActivo != 0L,
            fila.ComponenteRetirable != 0L,
            fila.SaldoMinimoCentavos,
            fila.AportePeriodicoCentavos,
            fila.Periodicidad,
            fila.ComponenteResolucionId,
            tasas);

        return new ProductoAhorroVigenteContexto(producto, componente);
    }

    /// <inheritdoc />
    public async Task<long> CalcularSiguienteCorrelativo(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var correlativo = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlMaxRowIdCuenta,
            parametros: null,
            ct).ConfigureAwait(false);

        if (correlativo < 1)
        {
            correlativo = 1;
        }

        while (true)
        {
            var numero = CuentaAhorro.FormatearNumeroCuenta(correlativo);
            var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
                transaccion,
                SqlExisteNumeroCuenta,
                new { numeroCuenta = numero.Valor },
                ct).ConfigureAwait(false);

            if (existe == 0L)
            {
                return correlativo;
            }

            correlativo++;
        }
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerTipoTransaccionDepositoAhorroId(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlObtenerTipoDepositoAhorro,
            parametros: null,
            ct);
    }

    /// <inheritdoc />
    public Task<TurnoCajaAbiertoContexto?> ObtenerTurnoAbierto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return ConsultaSql.ConsultarUnoEnTransaccion<TurnoCajaAbiertoContexto?>(
            transaccion,
            SqlObtenerTurnoAbierto,
            new { turnoId },
            ct);
    }

    /// <inheritdoc />
    public async Task<ContextoCaptacionesCaja> ObtenerContextoCaptaciones(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCaptaciones>(
            transaccion,
            SqlObtenerContextoCaptaciones,
            parametros: null,
            ct).ConfigureAwait(false);

        return fila is null
            ? new ContextoCaptacionesCaja(0, Dinero.Cero)
            : new ContextoCaptacionesCaja(checked((int)fila.SociosConSaldo), Dinero.DeCentavos(fila.TotalDepositosCentavos));
    }

    /// <inheritdoc />
    public async Task<(Dinero AcumuladoVentana, Dinero AcumuladoMes)> ObtenerAcumuladosEfectivoPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        DateOnly fechaOperativa,
        int diasVentana,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var inicioMes = new DateOnly(fechaOperativa.Year, fechaOperativa.Month, 1);
        var desdeVentana = fechaOperativa.AddDays(-(diasVentana - 1));
        var desdeConsulta = inicioMes < desdeVentana ? inicioMes : desdeVentana;

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaAcumuladosEfectivo>(
            transaccion,
            SqlObtenerAcumuladosEfectivoPersona,
            new { personaId, fechaOperativa, desdeVentana, inicioMes, desdeConsulta },
            ct).ConfigureAwait(false);

        return fila is null
            ? (Dinero.Cero, Dinero.Cero)
            : (Dinero.DeCentavos(fila.AcumuladoVentanaCentavos), Dinero.DeCentavos(fila.AcumuladoMesCentavos));
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarCuenta,
                new
                {
                    cuentaAhorroId = cuenta.CuentaAhorroId,
                    socioId = cuenta.SocioId,
                    numeroCuenta = cuenta.NumeroCuenta,
                    tipoCuenta = cuenta.TipoCuenta,
                    tipoDeposito = cuenta.TipoDeposito,
                    fechaApertura = cuenta.FechaApertura,
                    saldoContable = cuenta.SaldoContable,
                    saldoBloqueado = cuenta.SaldoBloqueado,
                    interesAcumulado = cuenta.InteresAcumulado,
                    saldoPromedioMes = cuenta.SaldoPromedioMes,
                    fechaUltimoMovimiento = cuenta.FechaUltimoMovimiento?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = cuenta.EstadoComoTexto(),
                    fechaCierre = cuenta.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    causalCierre = cuenta.CausalCierre,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        foreach (var movimiento in cuenta.Movimientos)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarMovimiento,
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
        }

        foreach (var saldo in cuenta.SaldosComponentes)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarSaldoComponente,
                    new
                    {
                        cuentaAhorroId = saldo.CuentaAhorroId,
                        componenteId = saldo.ComponenteId,
                        saldo = saldo.Saldo,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<CuentaAhorro?> ObtenerPorNumeroCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        string numeroCuenta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroCuenta);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCuenta>(
            transaccion,
            SqlObtenerPorNumeroCuenta,
            new { numeroCuenta = numeroCuenta.Trim() },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<CuentaDepositoResumen?> ObtenerResumenParaDeposito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? cuentaAhorroId,
        string? numeroCuenta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaResumenDeposito>(
            transaccion,
            SqlObtenerResumenParaDeposito,
            new
            {
                cuentaAhorroId = cuentaAhorroId?.ToString("D", CultureInfo.InvariantCulture),
                numeroCuenta = string.IsNullOrWhiteSpace(numeroCuenta) ? null : numeroCuenta.Trim(),
            },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var saldoContable = Dinero.DeCentavos(fila.SaldoContableCentavos);
        var saldoBloqueado = Dinero.DeCentavos(fila.SaldoBloqueadoCentavos);
        return new CuentaDepositoResumen(
            fila.CuentaAhorroId,
            fila.NumeroCuenta,
            fila.SocioId,
            fila.PersonaId,
            fila.EstadoSocio,
            fila.IdentificacionTitular,
            fila.NombreTitular,
            fila.EstadoCuenta,
            saldoContable,
            saldoBloqueado,
            saldoContable - saldoBloqueado);
    }

    /// <inheritdoc />
    public async Task RegistrarDeposito(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(movimiento);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarMovimiento,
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

        var filasActualizadas = await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarSaldoComponente,
                new
                {
                    cuentaAhorroId = cuenta.CuentaAhorroId,
                    componenteId = movimiento.ComponenteId,
                    saldo = movimiento.SaldoResultante,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (filasActualizadas == 0)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarSaldoComponente,
                    new
                    {
                        cuentaAhorroId = cuenta.CuentaAhorroId,
                        componenteId = movimiento.ComponenteId,
                        saldo = movimiento.SaldoResultante,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCuentaTrasDeposito,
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
    public Task IncrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlIncrementarSaldoSistemaTurno,
                new { turnoId, monto },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static async Task<CuentaAhorro> CargarDetalleAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        FilaCuenta fila,
        CancellationToken ct)
    {
        var estado = CuentaAhorro.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en aho_cuenta_ahorro: {fila.EstadoTexto}");
        }

        var filasSaldos = await ConsultaSql.ConsultarEnTransaccion<FilaSaldoComponente>(
            transaccion,
            SqlSaldosComponentes,
            new { cuentaAhorroId = fila.CuentaAhorroId },
            ct).ConfigureAwait(false);

        var maxSecuencia = await ConsultaSql.ConsultarUnoEnTransaccion<int>(
            transaccion,
            SqlMaxSecuenciaMovimiento,
            new { cuentaAhorroId = fila.CuentaAhorroId },
            ct).ConfigureAwait(false);

        DateOnly? fechaUltimoMov = string.IsNullOrWhiteSpace(fila.FechaUltimoMovimientoTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaUltimoMovimientoTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        DateOnly? fechaCierre = string.IsNullOrWhiteSpace(fila.FechaCierreTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaCierreTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        Guid? productoId = filasSaldos.Count > 0 ? filasSaldos[0].ProductoId : null;
        var saldos = filasSaldos.Select(s => new SaldoComponenteAhorro(
            s.CuentaAhorroId,
            s.ComponenteId,
            Dinero.DeCentavos(s.SaldoCentavos)));

        return CuentaAhorro.Reconstruir(
            fila.CuentaAhorroId,
            fila.SocioId,
            fila.NumeroCuenta,
            fila.TipoCuenta,
            fila.TipoDeposito,
            fila.FechaApertura,
            Dinero.DeCentavos(fila.SaldoContableCentavos),
            Dinero.DeCentavos(fila.SaldoBloqueadoCentavos),
            Dinero.DeCentavos(fila.InteresAcumuladoCentavos),
            Dinero.DeCentavos(fila.SaldoPromedioMesCentavos),
            fechaUltimoMov,
            estado.Valor,
            fechaCierre,
            fila.CausalCierre,
            productoId,
            saldos,
            maxSecuencia);
    }

    private sealed record FilaCuenta(
        Guid CuentaAhorroId,
        Guid SocioId,
        string NumeroCuenta,
        string TipoCuenta,
        string TipoDeposito,
        DateOnly FechaApertura,
        long SaldoContableCentavos,
        long SaldoBloqueadoCentavos,
        long InteresAcumuladoCentavos,
        long SaldoPromedioMesCentavos,
        string? FechaUltimoMovimientoTexto,
        string EstadoTexto,
        string? FechaCierreTexto,
        string? CausalCierre);

    private sealed record FilaSaldoComponente(
        Guid CuentaAhorroId,
        Guid ComponenteId,
        long SaldoCentavos,
        Guid ProductoId);

    private sealed record FilaProductoVigente(
        Guid ProductoId,
        string Tipo,
        string Codigo,
        string Nombre,
        string Estado,
        long MontoMinimoAperturaCentavos,
        Guid? ResolucionId,
        Guid? EvaluacionRiesgoId,
        DateOnly VigenteDesde,
        string? VigenteHastaTexto,
        string? RiesgosIdentificados,
        string? NivelRiesgo,
        string? Controles,
        DateOnly? FechaEvaluacion,
        Guid? EvaluacionResolucionId,
        Guid ComponenteId,
        string ComponenteCodigo,
        long ComponenteActivo,
        long ComponenteRetirable,
        long SaldoMinimoCentavos,
        long? AportePeriodicoCentavos,
        string? Periodicidad,
        Guid? ComponenteResolucionId);

    private sealed record FilaTasa(
        Guid TasaId,
        Guid ComponenteId,
        long TasaNominalAnualMillonesimas,
        DateOnly VigenteDesde,
        string? VigenteHastaTexto,
        Guid? ResolucionId);

    private sealed record FilaCaptaciones(
        long SociosConSaldo,
        long TotalDepositosCentavos);

    private sealed record FilaAcumuladosEfectivo(
        long AcumuladoVentanaCentavos,
        long AcumuladoMesCentavos);

    private sealed record FilaResumenDeposito(
        Guid CuentaAhorroId,
        string NumeroCuenta,
        Guid SocioId,
        Guid PersonaId,
        string EstadoSocio,
        string IdentificacionTitular,
        string NombreTitular,
        string EstadoCuenta,
        long SaldoContableCentavos,
        long SaldoBloqueadoCentavos);
}
