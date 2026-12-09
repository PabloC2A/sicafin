using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="AlertaCumplimiento"/>
/// (<c>reg_alerta_cumplimiento</c>; <c>CU-D12.8</c>, <c>SCRUM-145</c>, <c>ADR-035</c>).
/// </summary>
public sealed class AlertaCumplimientoRepositorio : IAlertaCumplimientoRepositorio
{
    public AlertaCumplimientoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<AlertaCumplimiento?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid alertaCumplimientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT alerta_cumplimiento_id AS AlertaCumplimientoId,
                   evaluacion_id AS EvaluacionId,
                   fecha AS Fecha,
                   estado AS Estado,
                   responsable_id AS ResponsableId,
                   justificacion AS Justificacion
            FROM reg_alerta_cumplimiento
            WHERE alerta_cumplimiento_id = @alertaCumplimientoId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaAlerta>(new CommandDefinition(
            sql,
            new { alertaCumplimientoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MapearAlerta(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AlertaCumplimientoDetalle>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        EstadoAlertaCumplimiento? estado,
        Guid? responsableId,
        Guid? reglaId,
        int limite = 200,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var limiteAcotado = Math.Clamp(limite, 1, 1000);
        string? estadoTexto = estado switch
        {
            EstadoAlertaCumplimiento.Abierta => AlertaCumplimiento.EstadoAbierta,
            EstadoAlertaCumplimiento.EnGestion => AlertaCumplimiento.EstadoEnGestion,
            EstadoAlertaCumplimiento.Cerrada => AlertaCumplimiento.EstadoCerrada,
            _ => null,
        };

        const string sql = """
            SELECT a.alerta_cumplimiento_id AS AlertaCumplimientoId,
                   a.evaluacion_id AS EvaluacionId,
                   a.fecha AS Fecha,
                   a.estado AS Estado,
                   a.responsable_id AS ResponsableId,
                   a.justificacion AS Justificacion,
                   e.regla_id AS ReglaId,
                   r.codigo AS CodigoRegla,
                   r.descripcion AS DescripcionRegla,
                   r.severidad AS SeveridadRegla,
                   e.fecha_corte AS FechaCorteEvaluacion,
                   e.valor_medido AS ValorMedido,
                   e.valor_limite AS ValorLimite,
                   e.resultado AS ResultadoEvaluacion
            FROM reg_alerta_cumplimiento a
            INNER JOIN reg_evaluacion_cumplimiento e ON e.evaluacion_id = a.evaluacion_id
            INNER JOIN reg_regla_cumplimiento r ON r.regla_id = e.regla_id
            WHERE (@estadoTexto IS NULL OR a.estado = @estadoTexto)
              AND (@responsableId IS NULL OR a.responsable_id = @responsableId)
              AND (@reglaId IS NULL OR e.regla_id = @reglaId)
            ORDER BY a.fecha DESC, a.rowid DESC
            LIMIT @limite;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaAlertaDetalle>(new CommandDefinition(
            sql,
            new
            {
                estadoTexto,
                responsableId = responsableId is { } r ? r.ToString("D") : null,
                reglaId = reglaId is { } reg ? reg.ToString("D") : null,
                limite = limiteAcotado,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(MapearDetalle)];
    }

    /// <inheritdoc />
    public async Task<EvaluacionCumplimientoResumen?> ObtenerEvaluacionPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid evaluacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT evaluacion_id AS EvaluacionId,
                   regla_id AS ReglaId,
                   transaccion_id AS TransaccionId,
                   fecha_corte AS FechaCorte,
                   valor_medido AS ValorMedido,
                   valor_limite AS ValorLimite,
                   resultado AS Resultado
            FROM reg_evaluacion_cumplimiento
            WHERE evaluacion_id = @evaluacionId;
            """;

        return await tx.Conexion.QuerySingleOrDefaultAsync<EvaluacionCumplimientoResumen>(new CommandDefinition(
            sql,
            new { evaluacionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<EvaluacionCumplimientoResumen?> ObtenerUltimaEvaluacionPorRegla(
        ITransaccionUnidadDeTrabajo tx,
        Guid reglaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT evaluacion_id AS EvaluacionId,
                   regla_id AS ReglaId,
                   transaccion_id AS TransaccionId,
                   fecha_corte AS FechaCorte,
                   valor_medido AS ValorMedido,
                   valor_limite AS ValorLimite,
                   resultado AS Resultado
            FROM reg_evaluacion_cumplimiento
            WHERE regla_id = @reglaId
            ORDER BY fecha_corte DESC, rowid DESC
            LIMIT 1;
            """;

        return await tx.Conexion.QuerySingleOrDefaultAsync<EvaluacionCumplimientoResumen>(new CommandDefinition(
            sql,
            new { reglaId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteUsuarioActivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid usuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM aud_usuario
                WHERE usuario_id = @usuarioId
                  AND estado = 'ACTIVO'
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { usuarioId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo tx,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cmp_archivo_digital
                WHERE archivo_id = @archivoId
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { archivoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        AlertaCumplimiento alerta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(alerta);

        const string sql = """
            INSERT INTO reg_alerta_cumplimiento (
                alerta_cumplimiento_id,
                evaluacion_id,
                fecha,
                estado,
                responsable_id,
                justificacion)
            VALUES (
                @alertaCumplimientoId,
                @evaluacionId,
                @fecha,
                @estado,
                @responsableId,
                @justificacion);
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                alertaCumplimientoId = alerta.AlertaCumplimientoId,
                evaluacionId = alerta.EvaluacionId,
                fecha = alerta.FechaUtc,
                estado = alerta.EstadoComoTexto(),
                responsableId = alerta.ResponsableId,
                justificacion = alerta.Justificacion,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarGestion(
        ITransaccionUnidadDeTrabajo tx,
        AlertaCumplimiento alerta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(alerta);

        const string sql = """
            UPDATE reg_alerta_cumplimiento
            SET estado = @estado,
                responsable_id = @responsableId,
                justificacion = @justificacion
            WHERE alerta_cumplimiento_id = @alertaCumplimientoId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                alertaCumplimientoId = alerta.AlertaCumplimientoId,
                estado = alerta.EstadoComoTexto(),
                responsableId = alerta.ResponsableId,
                justificacion = alerta.Justificacion,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static AlertaCumplimiento MapearAlerta(FilaAlerta fila)
    {
        var estado = AlertaCumplimiento.ParsearEstado(fila.Estado);
        return AlertaCumplimiento.Rehidratar(
            fila.AlertaCumplimientoId,
            fila.EvaluacionId,
            fila.Fecha,
            estado.EsExito ? estado.Valor : EstadoAlertaCumplimiento.Abierta,
            fila.ResponsableId,
            fila.Justificacion);
    }

    private static AlertaCumplimientoDetalle MapearDetalle(FilaAlertaDetalle fila)
    {
        var estado = AlertaCumplimiento.ParsearEstado(fila.Estado);
        var alerta = AlertaCumplimiento.Rehidratar(
            fila.AlertaCumplimientoId,
            fila.EvaluacionId,
            fila.Fecha,
            estado.EsExito ? estado.Valor : EstadoAlertaCumplimiento.Abierta,
            fila.ResponsableId,
            fila.Justificacion);

        return new AlertaCumplimientoDetalle(
            alerta,
            fila.ReglaId,
            fila.CodigoRegla,
            fila.DescripcionRegla,
            fila.SeveridadRegla,
            fila.FechaCorteEvaluacion,
            fila.ValorMedido,
            fila.ValorLimite,
            fila.ResultadoEvaluacion);
    }

    private sealed class FilaAlerta
    {
        public Guid AlertaCumplimientoId { get; init; }
        public Guid EvaluacionId { get; init; }
        public DateTimeOffset Fecha { get; init; }
        public string Estado { get; init; } = string.Empty;
        public Guid ResponsableId { get; init; }
        public string? Justificacion { get; init; }
    }

    private sealed class FilaAlertaDetalle
    {
        public Guid AlertaCumplimientoId { get; init; }
        public Guid EvaluacionId { get; init; }
        public DateTimeOffset Fecha { get; init; }
        public string Estado { get; init; } = string.Empty;
        public Guid ResponsableId { get; init; }
        public string? Justificacion { get; init; }
        public Guid ReglaId { get; init; }
        public string CodigoRegla { get; init; } = string.Empty;
        public string DescripcionRegla { get; init; } = string.Empty;
        public string SeveridadRegla { get; init; } = string.Empty;
        public DateOnly FechaCorteEvaluacion { get; init; }
        public long ValorMedido { get; init; }
        public long ValorLimite { get; init; }
        public string ResultadoEvaluacion { get; init; } = string.Empty;
    }
}
