using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>pla_alerta_lavado</c> (<c>SCRUM-84</c>, <c>ADR-035</c>).
/// </summary>
public sealed class AlertaLavadoRepositorio : IAlertaLavadoRepositorio
{
    private const string SqlObtenerOficialVigente = """
        SELECT oficial_id
        FROM pla_oficial_cumplimiento
        WHERE fecha_separacion IS NULL
          AND (vigencia_hasta IS NULL OR vigencia_hasta >= @fecha)
        ORDER BY fecha_calificacion DESC, oficial_id DESC
        LIMIT 1;
        """;

    private const string SqlObtenerSenalPorCodigo = """
        SELECT senal_id
        FROM pla_senal_alerta
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlObtenerContrapartePorPersona = """
        SELECT c.contraparte_id
        FROM pla_contraparte c
        WHERE c.persona_id = @personaId
          AND c.desde <= @fechaOperativa
          AND (c.hasta IS NULL OR c.hasta >= @fechaOperativa)
        ORDER BY CASE WHEN c.tipo_rol = 'SOCIO' THEN 0 ELSE 1 END,
                 c.desde DESC,
                 c.contraparte_id DESC
        LIMIT 1;
        """;

    private const string SqlObtenerContrapartePorSocio = """
        SELECT c.contraparte_id
        FROM per_socio s
        JOIN pla_contraparte c ON c.persona_id = s.persona_id
        WHERE s.socio_id = @socioId
          AND c.desde <= @fechaOperativa
          AND (c.hasta IS NULL OR c.hasta >= @fechaOperativa)
        ORDER BY CASE WHEN c.tipo_rol = 'SOCIO' THEN 0 ELSE 1 END,
                 c.desde DESC,
                 c.contraparte_id DESC
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO pla_alerta_lavado (
            alerta_lavado_id,
            contraparte_id,
            senal_id,
            transaccion_id,
            fecha,
            monto,
            motivo,
            estado,
            analisis,
            fecha_revision,
            decision,
            oficial_id
        ) VALUES (
            @alertaLavadoId,
            @contraparteId,
            @senalId,
            @transaccionId,
            @fecha,
            @monto,
            @motivo,
            @estado,
            @analisis,
            @fechaRevision,
            @decision,
            @oficialId
        );
        """;

    private const string SqlObtenerPorId = """
        SELECT alerta_lavado_id AS AlertaLavadoId,
               contraparte_id AS ContraparteIdTexto,
               senal_id AS SenalId,
               transaccion_id AS TransaccionIdTexto,
               fecha AS Fecha,
               monto AS MontoCentavos,
               motivo AS Motivo,
               estado AS Estado,
               analisis AS Analisis,
               fecha_revision AS FechaRevisionTexto,
               decision AS Decision,
               oficial_id AS OficialId
        FROM pla_alerta_lavado
        WHERE alerta_lavado_id = @alertaLavadoId
        LIMIT 1;
        """;

    private const string SqlObtenerFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado IN ('ABIERTA', 'EN_CIERRE')
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlActualizarAnalisis = """
        UPDATE pla_alerta_lavado
        SET estado = @estado,
            analisis = @analisis,
            fecha_revision = @fechaRevision,
            decision = @decision
        WHERE alerta_lavado_id = @alertaLavadoId;
        """;

    private const string SqlListar = """
        SELECT alerta_lavado_id AS AlertaLavadoId,
               contraparte_id AS ContraparteIdTexto,
               senal_id AS SenalId,
               transaccion_id AS TransaccionIdTexto,
               fecha AS Fecha,
               monto AS MontoCentavos,
               motivo AS Motivo,
               estado AS Estado,
               analisis AS Analisis,
               fecha_revision AS FechaRevisionTexto,
               decision AS Decision,
               oficial_id AS OficialId
        FROM pla_alerta_lavado
        WHERE (@estado IS NULL OR estado = @estado)
          AND (@decision IS NULL OR decision = @decision)
        ORDER BY fecha DESC, alerta_lavado_id DESC
        LIMIT @limite;
        """;

    public AlertaLavadoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerOficialCumplimientoVigente(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlObtenerOficialVigente,
            new { fecha },
            ct);
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerSenalAlertaPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlObtenerSenalPorCodigo,
            new { codigo },
            ct);
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerContrapartePorPersona(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlObtenerContrapartePorPersona,
            new { personaId, fechaOperativa },
            ct);
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerContrapartePorSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlObtenerContrapartePorSocio,
            new { socioId, fechaOperativa },
            ct);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        AlertaLavado alerta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(alerta);

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                alertaLavadoId = alerta.AlertaLavadoId,
                contraparteId = alerta.ContraparteId?.ToString("D", CultureInfo.InvariantCulture),
                senalId = alerta.SenalId,
                transaccionId = alerta.TransaccionId?.ToString("D", CultureInfo.InvariantCulture),
                fecha = alerta.Fecha,
                monto = alerta.Monto,
                motivo = alerta.Motivo,
                estado = alerta.Estado,
                analisis = alerta.Analisis,
                fechaRevision = alerta.FechaRevision?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                decision = alerta.Decision,
                oficialId = alerta.OficialId,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<AlertaLavado?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid alertaLavadoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaAlertaLavado>(
            tx,
            SqlObtenerPorId,
            new { alertaLavadoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        return MapearAlerta(fila);
    }

    /// <inheritdoc />
    public Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<DateOnly?>(
            tx,
            SqlObtenerFechaOperativaAbierta,
            parametros: null,
            ct);
    }

    /// <inheritdoc />
    public async Task<bool> ActualizarAnalisis(
        ITransaccionUnidadDeTrabajo tx,
        AlertaLavado alerta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(alerta);

        var filas = await tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarAnalisis,
            new
            {
                alertaLavadoId = alerta.AlertaLavadoId,
                estado = alerta.Estado,
                analisis = alerta.Analisis,
                fechaRevision = alerta.FechaRevision?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                decision = alerta.Decision,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas > 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AlertaLavado>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        string? estado = null,
        string? decision = null,
        int limite = 200,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var limiteEfectivo = Math.Clamp(limite, 1, 500);
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaAlertaLavado>(
            tx,
            SqlListar,
            new
            {
                estado = string.IsNullOrWhiteSpace(estado) ? null : estado.Trim().ToUpperInvariant(),
                decision = string.IsNullOrWhiteSpace(decision) ? null : decision.Trim().ToUpperInvariant(),
                limite = limiteEfectivo,
            },
            ct).ConfigureAwait(false);

        return filas.Select(MapearAlerta).ToArray();
    }

    private static AlertaLavado MapearAlerta(FilaAlertaLavado fila)
    {
        Guid? contraparteId = string.IsNullOrWhiteSpace(fila.ContraparteIdTexto)
            ? null
            : Guid.ParseExact(fila.ContraparteIdTexto, "D");
        Guid? transaccionId = string.IsNullOrWhiteSpace(fila.TransaccionIdTexto)
            ? null
            : Guid.ParseExact(fila.TransaccionIdTexto, "D");
        DateOnly? fechaRevision = string.IsNullOrWhiteSpace(fila.FechaRevisionTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaRevisionTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return AlertaLavado.Reconstituir(
            fila.AlertaLavadoId,
            contraparteId,
            fila.SenalId,
            transaccionId,
            fila.Fecha,
            Dinero.DeCentavos(fila.MontoCentavos),
            fila.Motivo ?? string.Empty,
            fila.Estado,
            fila.Analisis,
            fechaRevision,
            fila.Decision,
            fila.OficialId);
    }

    private sealed class FilaAlertaLavado
    {
        public Guid AlertaLavadoId { get; init; }
        public string? ContraparteIdTexto { get; init; }
        public Guid SenalId { get; init; }
        public string? TransaccionIdTexto { get; init; }
        public DateOnly Fecha { get; init; }
        public long MontoCentavos { get; init; }
        public string? Motivo { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? Analisis { get; init; }
        public string? FechaRevisionTexto { get; init; }
        public string? Decision { get; init; }
        public Guid OficialId { get; init; }
    }
}
