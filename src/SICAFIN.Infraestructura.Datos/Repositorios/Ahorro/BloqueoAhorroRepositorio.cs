using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;

/// <summary>
/// Repositorio SQL directo con Dapper para bloqueos y retenciones sobre cuentas de ahorro
/// (<c>aho_bloqueo_ahorro</c>, <c>aho_cuenta_ahorro</c>, <c>v_aho_saldo_disponible</c>;
/// <c>SCRUM-144 / CU-D3.8</c>, <c>ADR-035</c>).
/// </summary>
public sealed class BloqueoAhorroRepositorio : IBloqueoAhorroRepositorio
{
    private const string ColumnasBloqueo = """
        SELECT b.bloqueo_id AS BloqueoId,
               b.cuenta_ahorro_id AS CuentaAhorroIdTexto,
               b.tipo AS TipoTexto,
               b.credito_id AS CreditoIdTexto,
               b.valor AS ValorCentavos,
               b.desde AS Desde,
               b.hasta AS HastaTexto,
               b.estado AS EstadoTexto,
               b.orden_numero AS OrdenNumero,
               b.orden_autoridad AS OrdenAutoridad,
               b.orden_recibida_en AS OrdenRecibidaEnTexto,
               b.ratificacion_numero AS RatificacionNumero,
               b.levantamiento_numero AS LevantamientoNumero
        FROM aho_bloqueo_ahorro b
        """;

    private const string SqlObtenerPorId = $"{ColumnasBloqueo}\r\nWHERE b.bloqueo_id = @bloqueoId\r\nLIMIT 1;";

    private const string SqlListarPorCuenta = $"""
        {ColumnasBloqueo}
        WHERE b.cuenta_ahorro_id = @cuentaAhorroId
        ORDER BY b.desde DESC, b.rowid DESC;
        """;

    private const string SqlListarVigentesPorCuenta = $"""
        {ColumnasBloqueo}
        WHERE b.cuenta_ahorro_id = @cuentaAhorroId
          AND b.estado = 'VIGENTE'
          AND b.hasta IS NULL
        ORDER BY b.desde DESC, b.rowid DESC;
        """;

    private const string SqlDisponibilidadCuenta = """
        SELECT COALESCE((
                   SELECT SUM(b.valor)
                   FROM aho_bloqueo_ahorro b
                   WHERE b.cuenta_ahorro_id = c.cuenta_ahorro_id
                     AND b.estado = 'VIGENTE'
                     AND b.hasta IS NULL
               ), 0) AS SaldoBloqueadoVigenteCentavos,
               COALESCE(v.saldo_disponible, 0) AS SaldoDisponibleVistaCentavos
        FROM aho_cuenta_ahorro c
        LEFT JOIN v_aho_saldo_disponible v ON v.cuenta_ahorro_id = c.cuenta_ahorro_id
        WHERE c.cuenta_ahorro_id = @cuentaAhorroId
        LIMIT 1;
        """;

    private const string SqlTipoTransaccionPorCodigo = """
        SELECT tipo_id
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlListarFeriadosVigentes = """
        SELECT fecha
        FROM reg_feriado
        WHERE fecha >= @desde
          AND fecha <= @hasta
          AND vigente_desde <= fecha
          AND (vigente_hasta IS NULL OR vigente_hasta >= fecha)
        ORDER BY fecha ASC;
        """;

    private const string SqlPoliticaRetencionExiste = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aud_politica_retencion
            WHERE politica_retencion_id = @politicaRetencionId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertarBloqueo = """
        INSERT INTO aho_bloqueo_ahorro (
            bloqueo_id, cuenta_ahorro_id, tipo, credito_id, valor,
            desde, hasta, estado, orden_numero, orden_autoridad,
            orden_recibida_en, ratificacion_numero, levantamiento_numero
        ) VALUES (
            @bloqueoId, @cuentaAhorroId, @tipo, @creditoId, @valor,
            @desde, @hasta, @estado, @ordenNumero, @ordenAutoridad,
            @ordenRecibidaEn, @ratificacionNumero, @levantamientoNumero
        );
        """;

    private const string SqlActualizarBloqueo = """
        UPDATE aho_bloqueo_ahorro
        SET valor = @valor,
            hasta = @hasta,
            estado = @estado,
            ratificacion_numero = @ratificacionNumero,
            levantamiento_numero = @levantamientoNumero
        WHERE bloqueo_id = @bloqueoId;
        """;

    private const string SqlActualizarCuentaEstadoYBloqueado = """
        UPDATE aho_cuenta_ahorro
        SET saldo_bloqueado = @saldoBloqueado,
            estado = @estado
        WHERE cuenta_ahorro_id = @cuentaAhorroId;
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

    private const string SqlActualizarCuentaTrasTraslado = """
        UPDATE aho_cuenta_ahorro
        SET saldo_contable = @saldoContable,
            saldo_bloqueado = @saldoBloqueado,
            fecha_ultimo_movimiento = @fechaUltimoMovimiento,
            estado = @estado
        WHERE cuenta_ahorro_id = @cuentaAhorroId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public BloqueoAhorroRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<BloqueoAhorro?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid bloqueoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaBloqueo>(
            transaccion,
            SqlObtenerPorId,
            new { bloqueoId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BloqueoAhorro>> ListarPorCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaBloqueo>(
            transaccion,
            SqlListarPorCuenta,
            new { cuentaAhorroId },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BloqueoAhorro>> ListarVigentesPorCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaBloqueo>(
            transaccion,
            SqlListarVigentesPorCuenta,
            new { cuentaAhorroId },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public async Task<(Dinero SaldoBloqueadoVigente, Dinero SaldoDisponibleVista)> ObtenerDisponibilidadCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDisponibilidad>(
            transaccion,
            SqlDisponibilidadCuenta,
            new { cuentaAhorroId },
            ct).ConfigureAwait(false);

        return fila is null
            ? (Dinero.Cero, Dinero.Cero)
            : (Dinero.DeCentavos(fila.SaldoBloqueadoVigenteCentavos), Dinero.DeCentavos(fila.SaldoDisponibleVistaCentavos));
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerTipoTransaccionIdPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlTipoTransaccionPorCodigo,
            new { codigo },
            ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<DateOnly>(
            transaccion,
            SqlListarFeriadosVigentes,
            new { desde, hasta },
            ct).ConfigureAwait(false);

        return filas.ToHashSet();
    }

    /// <inheritdoc />
    public async Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlPoliticaRetencionExiste,
            new { politicaRetencionId },
            ct).ConfigureAwait(false);

        return existe != 0L;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(bloqueo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarBloqueo,
                new
                {
                    bloqueoId = bloqueo.BloqueoId,
                    cuentaAhorroId = bloqueo.CuentaAhorroId?.ToString("D", CultureInfo.InvariantCulture),
                    tipo = bloqueo.TipoComoTexto(),
                    creditoId = bloqueo.CreditoId?.ToString("D", CultureInfo.InvariantCulture),
                    valor = bloqueo.Valor,
                    desde = bloqueo.Desde,
                    hasta = bloqueo.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = bloqueo.EstadoComoTexto(),
                    ordenNumero = bloqueo.OrdenNumero,
                    ordenAutoridad = bloqueo.OrdenAutoridad,
                    ordenRecibidaEn = bloqueo.OrdenRecibidaEnUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    ratificacionNumero = bloqueo.RatificacionNumero,
                    levantamientoNumero = bloqueo.LevantamientoNumero,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(bloqueo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarBloqueo,
                new
                {
                    bloqueoId = bloqueo.BloqueoId,
                    valor = bloqueo.Valor,
                    hasta = bloqueo.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = bloqueo.EstadoComoTexto(),
                    ratificacionNumero = bloqueo.RatificacionNumero,
                    levantamientoNumero = bloqueo.LevantamientoNumero,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarEstadoYSaldoBloqueadoCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCuentaEstadoYBloqueado,
                new
                {
                    cuentaAhorroId = cuenta.CuentaAhorroId,
                    saldoBloqueado = cuenta.SaldoBloqueado,
                    estado = cuenta.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task RegistrarTrasladoFondos(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(bloqueo);
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(movimiento);

        await Actualizar(transaccion, bloqueo, ct).ConfigureAwait(false);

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

        var filas = await transaccion.Conexion.ExecuteAsync(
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

        if (filas == 0)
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
                SqlActualizarCuentaTrasTraslado,
                new
                {
                    cuentaAhorroId = cuenta.CuentaAhorroId,
                    saldoContable = cuenta.SaldoContable,
                    saldoBloqueado = cuenta.SaldoBloqueado,
                    fechaUltimoMovimiento = cuenta.FechaUltimoMovimiento?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = cuenta.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static BloqueoAhorro Mapear(FilaBloqueo fila)
    {
        var tipo = BloqueoAhorro.ParsearTipo(fila.TipoTexto);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de bloqueo no reconocido en aho_bloqueo_ahorro: {fila.TipoTexto}");
        }

        var estado = BloqueoAhorro.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado de bloqueo no reconocido en aho_bloqueo_ahorro: {fila.EstadoTexto}");
        }

        Guid? cuentaId = string.IsNullOrWhiteSpace(fila.CuentaAhorroIdTexto)
            ? null
            : Guid.ParseExact(fila.CuentaAhorroIdTexto, "D");

        Guid? creditoId = string.IsNullOrWhiteSpace(fila.CreditoIdTexto)
            ? null
            : Guid.ParseExact(fila.CreditoIdTexto, "D");

        DateOnly? hasta = string.IsNullOrWhiteSpace(fila.HastaTexto)
            ? null
            : DateOnly.ParseExact(fila.HastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        DateTimeOffset? recibida = string.IsNullOrWhiteSpace(fila.OrdenRecibidaEnTexto)
            ? null
            : DateTimeOffset.Parse(fila.OrdenRecibidaEnTexto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        return BloqueoAhorro.Reconstruir(
            fila.BloqueoId,
            cuentaId,
            tipo.Valor,
            creditoId,
            Dinero.DeCentavos(fila.ValorCentavos),
            fila.Desde,
            hasta,
            estado.Valor,
            fila.OrdenNumero,
            fila.OrdenAutoridad,
            recibida,
            fila.RatificacionNumero,
            fila.LevantamientoNumero);
    }

    private sealed record FilaBloqueo(
        Guid BloqueoId,
        string? CuentaAhorroIdTexto,
        string TipoTexto,
        string? CreditoIdTexto,
        long ValorCentavos,
        DateOnly Desde,
        string? HastaTexto,
        string EstadoTexto,
        string? OrdenNumero,
        string? OrdenAutoridad,
        string? OrdenRecibidaEnTexto,
        string? RatificacionNumero,
        string? LevantamientoNumero);

    private sealed record FilaDisponibilidad(
        long SaldoBloqueadoVigenteCentavos,
        long SaldoDisponibleVistaCentavos);
}
