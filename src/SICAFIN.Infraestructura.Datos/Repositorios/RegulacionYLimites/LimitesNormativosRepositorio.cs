using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio Dapper de soporte para la verificación de límites normativos y el registro de alertas
/// PLA por rechazo de tope RESU (<c>SCRUM-85</c>, <c>ADR-035</c>).
/// </summary>
public sealed class LimitesNormativosRepositorio : ILimitesNormativosRepositorio
{
    internal const string SqlObtenerFechaOperativaVigente = """
        SELECT fecha_negocio AS Fecha
        FROM reg_fecha_operativa
        WHERE estado IN ('ABIERTA', 'EN_CIERRE')
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    internal const string SqlObtenerTopeResuCuenta = """
        SELECT cuenta_ahorro_id AS CuentaAhorroId,
               socio_id AS SocioId,
               saldo AS SaldoActualCentavos,
               creditos_ventana AS CreditosVentanaCentavos
        FROM v_pla_tope_resu
        WHERE cuenta_ahorro_id = @cuentaAhorroId
        LIMIT 1;
        """;

    internal const string SqlContarOficinas = """
        SELECT count(*)
        FROM reg_oficina;
        """;

    internal const string SqlObtenerOficialCumplimientoVigente = """
        SELECT oficial_id AS OficialId
        FROM pla_oficial_cumplimiento
        WHERE fecha_separacion IS NULL
          AND (vigencia_hasta IS NULL OR vigencia_hasta >= @fecha)
        ORDER BY fecha_calificacion DESC, oficial_id DESC
        LIMIT 1;
        """;

    internal const string SqlObtenerSenalAlertaPorCodigo = """
        SELECT senal_id AS SenalId
        FROM pla_senal_alerta
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    internal const string SqlObtenerContrapartePorSocio = """
        SELECT c.contraparte_id AS ContraparteId
        FROM per_socio s
        JOIN pla_contraparte c ON c.persona_id = s.persona_id
        LEFT JOIN reg_fecha_operativa fo ON fo.estado IN ('ABIERTA', 'EN_CIERRE')
        WHERE s.socio_id = @socioId
          AND (c.hasta IS NULL OR (fo.fecha_negocio IS NOT NULL AND c.hasta >= fo.fecha_negocio))
          AND (fo.fecha_negocio IS NULL OR c.desde <= fo.fecha_negocio)
        ORDER BY CASE WHEN c.tipo_rol = 'SOCIO' THEN 0 ELSE 1 END,
                 c.desde DESC,
                 c.contraparte_id DESC
        LIMIT 1;
        """;

    internal const string SqlInsertarAlertaLavado = """
        INSERT INTO pla_alerta_lavado (
            alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha,
            monto, motivo, estado, analisis, fecha_revision, decision, oficial_id
        ) VALUES (
            @alertaLavadoId, @contraparteId, @senalId, NULL, @fecha,
            @monto, @motivo, 'PENDIENTE', NULL, NULL, NULL, @oficialId
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public LimitesNormativosRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaVigente(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaFecha>(
            new CommandDefinition(
                SqlObtenerFechaOperativaVigente,
                transaction: tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila?.Fecha;
    }

    /// <inheritdoc />
    public async Task<TopeResuCuentaDatos?> ObtenerTopeResuCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaTopeResu>(
            new CommandDefinition(
                SqlObtenerTopeResuCuenta,
                new { cuentaAhorroId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : new TopeResuCuentaDatos(
                fila.CuentaAhorroId,
                fila.SocioId,
                Dinero.DeCentavos(fila.SaldoActualCentavos),
                Dinero.DeCentavos(fila.CreditosVentanaCentavos));
    }

    /// <inheritdoc />
    public Task<int> ContarOficinas(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return tx.Conexion.ExecuteScalarAsync<int>(
            new CommandDefinition(
                SqlContarOficinas,
                transaction: tx.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerOficialCumplimientoVigente(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaIdentificador>(
            new CommandDefinition(
                SqlObtenerOficialCumplimientoVigente,
                new { fecha },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila?.Id;
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerSenalAlertaPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaSenal>(
            new CommandDefinition(
                SqlObtenerSenalAlertaPorCodigo,
                new { codigo },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila?.SenalId;
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerContrapartePorSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaContraparte>(
            new CommandDefinition(
                SqlObtenerContrapartePorSocio,
                new { socioId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila?.ContraparteId;
    }

    /// <inheritdoc />
    public Task InsertarAlertaLavado(
        ITransaccionUnidadDeTrabajo tx,
        AlertaLavadoRegistro alerta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(alerta);

        return tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarAlertaLavado,
                new
                {
                    alertaLavadoId = alerta.AlertaLavadoId,
                    contraparteId = alerta.ContraparteId,
                    senalId = alerta.SenalId,
                    fecha = alerta.Fecha,
                    monto = alerta.Monto,
                    motivo = alerta.Motivo,
                    oficialId = alerta.OficialId,
                },
                tx.Transaccion,
                cancellationToken: ct));
    }

    private sealed class FilaFecha
    {
        public DateOnly Fecha { get; init; }
    }

    private sealed class FilaTopeResu
    {
        public Guid CuentaAhorroId { get; init; }
        public Guid SocioId { get; init; }
        public long SaldoActualCentavos { get; init; }
        public long CreditosVentanaCentavos { get; init; }
    }

    private sealed class FilaIdentificador
    {
        public Guid OficialId { get; init; }
        public Guid Id => OficialId;
    }

    private sealed class FilaSenal
    {
        public Guid SenalId { get; init; }
    }

    private sealed class FilaContraparte
    {
        public Guid ContraparteId { get; init; }
    }
}
