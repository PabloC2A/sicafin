using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;

/// <summary>
/// Repositorio SQL directo con Dapper para planes de acción y seguimientos de auditoría
/// (<c>aud_plan_accion</c>, <c>aud_seguimiento</c>, <c>aud_evidencia</c>; <c>SCRUM-120</c>, <c>ADR-035</c>).
/// </summary>
public sealed class PlanAccionAuditoriaRepositorio : IPlanAccionAuditoriaRepositorio
{
    private const string SqlObtenerHallazgoPorId = """
        SELECT hallazgo_id AS HallazgoId,
               auditoria_id AS AuditoriaId,
               titulo AS Titulo,
               condicion AS Condicion,
               criterio AS Criterio,
               articulo_id AS ArticuloId,
               riesgo AS Riesgo,
               recomendacion AS Recomendacion
        FROM aud_hallazgo
        WHERE hallazgo_id = @hallazgoId
        LIMIT 1;
        """;

    private const string SqlExisteUsuarioActivo = """
        SELECT EXISTS (
            SELECT 1
            FROM aud_usuario
            WHERE usuario_id = @usuarioId
              AND estado = 'ACTIVO'
              AND fecha_baja IS NULL
        );
        """;

    private const string SqlInsertarPlanAccion = """
        INSERT INTO aud_plan_accion (
            plan_accion_id, hallazgo_id, accion, responsable_id, fecha_compromiso, estado
        ) VALUES (
            @planAccionId, @hallazgoId, @accion, @responsableId, @fechaCompromiso, @estado
        );
        """;

    private const string SqlObtenerPlanAccionPorId = """
        SELECT plan_accion_id AS PlanAccionId,
               hallazgo_id AS HallazgoId,
               accion AS Accion,
               responsable_id AS ResponsableId,
               fecha_compromiso AS FechaCompromiso,
               estado AS Estado
        FROM aud_plan_accion
        WHERE plan_accion_id = @planAccionId
        LIMIT 1;
        """;

    private const string SqlActualizarEstadoPlanAccion = """
        UPDATE aud_plan_accion
        SET estado = @estado
        WHERE plan_accion_id = @planAccionId;
        """;

    private const string SqlInsertarSeguimiento = """
        INSERT INTO aud_seguimiento (
            seguimiento_id, plan_accion_id, fecha, avance, verificado_por
        ) VALUES (
            @seguimientoId, @planAccionId, @fecha, @avance, @verificadoPor
        );
        """;

    private const string SqlListarSeguimientosPorPlan = """
        SELECT seguimiento_id AS SeguimientoId,
               plan_accion_id AS PlanAccionId,
               fecha AS Fecha,
               avance AS Avance,
               verificado_por AS VerificadoPor
        FROM aud_seguimiento
        WHERE plan_accion_id = @planAccionId
        ORDER BY fecha ASC, seguimiento_id ASC;
        """;

    private const string SqlListarEvidenciasPorHallazgo = """
        SELECT evidencia_id AS EvidenciaId,
               hallazgo_id AS HallazgoId,
               archivo_id AS ArchivoId
        FROM aud_evidencia
        WHERE hallazgo_id = @hallazgoId
        ORDER BY evidencia_id ASC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public PlanAccionAuditoriaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Hallazgo?> ObtenerHallazgoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid hallazgoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaHallazgo>(
            new CommandDefinition(
                SqlObtenerHallazgoPorId,
                new { hallazgoId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : Hallazgo.Reconstruir(
                fila.HallazgoId,
                fila.AuditoriaId,
                fila.Titulo,
                fila.Condicion,
                fila.Criterio,
                fila.ArticuloId,
                fila.Riesgo,
                fila.Recomendacion);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteUsuarioActivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExisteUsuarioActivo,
            new { usuarioId },
            ct).ConfigureAwait(false);

        return existe == 1;
    }

    /// <inheritdoc />
    public Task InsertarPlanAccion(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanAccion plan,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(plan);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarPlanAccion,
                new
                {
                    planAccionId = plan.PlanAccionId,
                    hallazgoId = plan.HallazgoId,
                    accion = plan.Accion,
                    responsableId = plan.ResponsableId,
                    fechaCompromiso = plan.FechaCompromiso,
                    estado = plan.Estado,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<PlanAccion?> ObtenerPlanAccionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planAccionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPlanAccion>(
            new CommandDefinition(
                SqlObtenerPlanAccionPorId,
                new { planAccionId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : PlanAccion.Reconstruir(
                fila.PlanAccionId,
                fila.HallazgoId,
                fila.Accion,
                fila.ResponsableId,
                fila.FechaCompromiso,
                fila.Estado);
    }

    /// <inheritdoc />
    public Task ActualizarEstadoPlanAccion(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanAccion plan,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(plan);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstadoPlanAccion,
                new
                {
                    planAccionId = plan.PlanAccionId,
                    estado = plan.Estado,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarSeguimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        SeguimientoPlanAccion seguimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(seguimiento);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSeguimiento,
                new
                {
                    seguimientoId = seguimiento.SeguimientoId,
                    planAccionId = seguimiento.PlanAccionId,
                    fecha = seguimiento.Fecha,
                    avance = seguimiento.Avance,
                    verificadoPor = seguimiento.VerificadoPor,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SeguimientoPlanAccion>> ListarSeguimientosPorPlan(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planAccionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaSeguimiento>(
            transaccion,
            SqlListarSeguimientosPorPlan,
            new { planAccionId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => SeguimientoPlanAccion.Reconstruir(
                f.SeguimientoId,
                f.PlanAccionId,
                f.Fecha,
                f.Avance,
                f.VerificadoPor))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EvidenciaAuditoria>> ListarEvidenciasPorHallazgo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid hallazgoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaEvidencia>(
            transaccion,
            SqlListarEvidenciasPorHallazgo,
            new { hallazgoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => EvidenciaAuditoria.Reconstruir(f.EvidenciaId, f.HallazgoId, f.ArchivoId))
            .ToArray();
    }

    private sealed class FilaHallazgo
    {
        public Guid HallazgoId { get; init; }

        public Guid AuditoriaId { get; init; }

        public string Titulo { get; init; } = string.Empty;

        public string Condicion { get; init; } = string.Empty;

        public string Criterio { get; init; } = string.Empty;

        public Guid ArticuloId { get; init; }

        public string Riesgo { get; init; } = string.Empty;

        public string Recomendacion { get; init; } = string.Empty;
    }

    private sealed class FilaPlanAccion
    {
        public Guid PlanAccionId { get; init; }

        public Guid HallazgoId { get; init; }

        public string Accion { get; init; } = string.Empty;

        public Guid ResponsableId { get; init; }

        public DateOnly? FechaCompromiso { get; init; }

        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaSeguimiento
    {
        public Guid SeguimientoId { get; init; }

        public Guid PlanAccionId { get; init; }

        public DateOnly Fecha { get; init; }

        public string Avance { get; init; } = string.Empty;

        public Guid? VerificadoPor { get; init; }
    }

    private sealed class FilaEvidencia
    {
        public Guid EvidenciaId { get; init; }

        public Guid HallazgoId { get; init; }

        public Guid? ArchivoId { get; init; }
    }
}
