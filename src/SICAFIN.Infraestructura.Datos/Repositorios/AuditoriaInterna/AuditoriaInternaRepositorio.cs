using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;

/// <summary>
/// Repositorio SQL directo con Dapper para el módulo D14 Control y auditoría
/// (<c>aud_auditor</c>, <c>aud_plan_trabajo_control</c>, <c>aud_auditoria</c>, <c>aud_hallazgo</c>,
/// <c>aud_evidencia</c> y <c>aud_verificacion_independiente_pla</c>; <c>SCRUM-119</c>, <c>ADR-035</c>).
/// </summary>
public sealed class AuditoriaInternaRepositorio : IAuditoriaInternaRepositorio
{
    private const string SqlExistePersona = """
        SELECT EXISTS (SELECT 1 FROM per_persona WHERE persona_id = @personaId);
        """;

    private const string SqlPersonaTieneRolOperativoIncompatible = """
        SELECT EXISTS (
            SELECT 1
            FROM aud_usuario u
            JOIN aud_usuario_rol ur ON ur.usuario_id = u.usuario_id
            JOIN aud_rol r ON r.rol_id = ur.rol_id
            WHERE u.persona_id = @personaId
              AND u.estado = 'ACTIVO'
              AND r.nombre <> 'AUDITOR'
              AND COALESCE(
                  (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                  ur.desde
              ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
        );
        """;

    private const string SqlObtenerAuditorPorId = """
        SELECT auditor_id AS AuditorId,
               persona_id AS PersonaId,
               tipo AS Tipo,
               registro_calificacion_seps AS RegistroCalificacionSeps
        FROM aud_auditor
        WHERE auditor_id = @auditorId
        LIMIT 1;
        """;

    private const string SqlObtenerAuditorPorPersona = """
        SELECT auditor_id AS AuditorId,
               persona_id AS PersonaId,
               tipo AS Tipo,
               registro_calificacion_seps AS RegistroCalificacionSeps
        FROM aud_auditor
        WHERE persona_id = @personaId
        ORDER BY auditor_id ASC
        LIMIT 1;
        """;

    private const string SqlInsertarAuditor = """
        INSERT INTO aud_auditor (
            auditor_id, persona_id, tipo, registro_calificacion_seps
        ) VALUES (
            @auditorId, @personaId, @tipo, @registroCalificacionSeps
        );
        """;

    private const string SqlActualizarAuditor = """
        UPDATE aud_auditor
        SET tipo = @tipo,
            registro_calificacion_seps = @registroCalificacionSeps
        WHERE auditor_id = @auditorId;
        """;

    private const string SqlInsertarPlanTrabajo = """
        INSERT INTO aud_plan_trabajo_control (
            plan_control_id, anio, actividades, resolucion_id
        ) VALUES (
            @planControlId, @anio, @actividades, @resolucionId
        );
        """;

    private const string SqlObtenerPlanTrabajoPorId = """
        SELECT plan_control_id AS PlanControlId,
               anio AS Anio,
               actividades AS Actividades,
               resolucion_id AS ResolucionId
        FROM aud_plan_trabajo_control
        WHERE plan_control_id = @planControlId
        LIMIT 1;
        """;

    private const string SqlInsertarAuditoria = """
        INSERT INTO aud_auditoria (
            auditoria_id, auditor_id, plan_control_id, resolucion_id, tipo,
            periodo_desde, periodo_hasta, opinion, archivo_informe_id
        ) VALUES (
            @auditoriaId, @auditorId, @planControlId, @resolucionId, @tipo,
            @periodoDesde, @periodoHasta, @opinion, @archivoInformeId
        );
        """;

    private const string SqlObtenerAuditoriaPorId = """
        SELECT auditoria_id AS AuditoriaId,
               auditor_id AS AuditorId,
               plan_control_id AS PlanControlId,
               resolucion_id AS ResolucionId,
               tipo AS Tipo,
               periodo_desde AS PeriodoDesde,
               periodo_hasta AS PeriodoHasta,
               opinion AS Opinion,
               archivo_informe_id AS ArchivoInformeId
        FROM aud_auditoria
        WHERE auditoria_id = @auditoriaId
        LIMIT 1;
        """;

    private const string SqlActualizarInformeAuditoria = """
        UPDATE aud_auditoria
        SET periodo_hasta = @periodoHasta,
            opinion = @opinion,
            archivo_informe_id = @archivoInformeId
        WHERE auditoria_id = @auditoriaId;
        """;

    private const string SqlInsertarHallazgo = """
        INSERT INTO aud_hallazgo (
            hallazgo_id, auditoria_id, titulo, condicion, criterio,
            articulo_id, riesgo, recomendacion
        ) VALUES (
            @hallazgoId, @auditoriaId, @titulo, @condicion, @criterio,
            @articuloId, @riesgo, @recomendacion
        );
        """;

    private const string SqlInsertarEvidencia = """
        INSERT INTO aud_evidencia (
            evidencia_id, hallazgo_id, archivo_id
        ) VALUES (
            @evidenciaId, @hallazgoId, @archivoId
        );
        """;

    private const string SqlListarHallazgosPorAuditoria = """
        SELECT hallazgo_id AS HallazgoId,
               auditoria_id AS AuditoriaId,
               titulo AS Titulo,
               condicion AS Condicion,
               criterio AS Criterio,
               articulo_id AS ArticuloId,
               riesgo AS Riesgo,
               recomendacion AS Recomendacion
        FROM aud_hallazgo
        WHERE auditoria_id = @auditoriaId
        ORDER BY hallazgo_id ASC;
        """;

    private const string SqlListarEvidenciasPorAuditoria = """
        SELECT e.evidencia_id AS EvidenciaId,
               e.hallazgo_id AS HallazgoId,
               e.archivo_id AS ArchivoId
        FROM aud_evidencia e
        JOIN aud_hallazgo h ON h.hallazgo_id = e.hallazgo_id
        WHERE h.auditoria_id = @auditoriaId
        ORDER BY e.evidencia_id ASC;
        """;

    private const string SqlInsertarVerificacionPla = """
        INSERT INTO aud_verificacion_independiente_pla (
            verificacion_pla_id, auditoria_id, anio, conclusion
        ) VALUES (
            @verificacionPlaId, @auditoriaId, @anio, @conclusion
        );
        """;

    private const string SqlObtenerVerificacionPlaPorAuditoria = """
        SELECT verificacion_pla_id AS VerificacionPlaId,
               auditoria_id AS AuditoriaId,
               anio AS Anio,
               conclusion AS Conclusion
        FROM aud_verificacion_independiente_pla
        WHERE auditoria_id = @auditoriaId
        LIMIT 1;
        """;

    private const string SqlExisteArticuloNorma = """
        SELECT EXISTS (SELECT 1 FROM reg_articulo_norma WHERE articulo_id = @articuloId);
        """;

    private const string SqlExisteArchivoDigital = """
        SELECT EXISTS (SELECT 1 FROM cmp_archivo_digital WHERE archivo_id = @archivoId);
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public AuditoriaInternaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExistePersona,
            new { personaId },
            ct).ConfigureAwait(false);

        return existe == 1;
    }

    /// <inheritdoc />
    public async Task<bool> PersonaTieneRolOperativoIncompatible(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var incompatible = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlPersonaTieneRolOperativoIncompatible,
            new { personaId },
            ct).ConfigureAwait(false);

        return incompatible == 1;
    }

    /// <inheritdoc />
    public async Task<Auditor?> ObtenerAuditorPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditorId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaAuditor>(
            new CommandDefinition(
                SqlObtenerAuditorPorId,
                new { auditorId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : Auditor.Reconstruir(fila.AuditorId, fila.PersonaId, fila.Tipo, fila.RegistroCalificacionSeps);
    }

    /// <inheritdoc />
    public async Task<Auditor?> ObtenerAuditorPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaAuditor>(
            new CommandDefinition(
                SqlObtenerAuditorPorPersona,
                new { personaId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : Auditor.Reconstruir(fila.AuditorId, fila.PersonaId, fila.Tipo, fila.RegistroCalificacionSeps);
    }

    /// <inheritdoc />
    public Task InsertarAuditor(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditor auditor,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(auditor);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarAuditor,
                new
                {
                    auditorId = auditor.AuditorId,
                    personaId = auditor.PersonaId,
                    tipo = auditor.Tipo,
                    registroCalificacionSeps = auditor.RegistroCalificacionSeps,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarAuditor(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditor auditor,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(auditor);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarAuditor,
                new
                {
                    auditorId = auditor.AuditorId,
                    tipo = auditor.Tipo,
                    registroCalificacionSeps = auditor.RegistroCalificacionSeps,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarPlanTrabajo(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanTrabajoControl plan,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(plan);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarPlanTrabajo,
                new
                {
                    planControlId = plan.PlanControlId,
                    anio = plan.Anio,
                    actividades = plan.Actividades,
                    resolucionId = plan.ResolucionId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<PlanTrabajoControl?> ObtenerPlanTrabajoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planControlId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPlanTrabajo>(
            new CommandDefinition(
                SqlObtenerPlanTrabajoPorId,
                new { planControlId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : PlanTrabajoControl.Reconstruir(fila.PlanControlId, fila.Anio, fila.Actividades, fila.ResolucionId);
    }

    /// <inheritdoc />
    public Task InsertarAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditoria auditoria,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(auditoria);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarAuditoria,
                new
                {
                    auditoriaId = auditoria.AuditoriaId,
                    auditorId = auditoria.AuditorId,
                    planControlId = auditoria.PlanControlId,
                    resolucionId = auditoria.ResolucionId,
                    tipo = auditoria.Tipo,
                    periodoDesde = auditoria.PeriodoDesde,
                    periodoHasta = auditoria.PeriodoHasta,
                    opinion = auditoria.Opinion,
                    archivoInformeId = auditoria.ArchivoInformeId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<Auditoria?> ObtenerAuditoriaPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaAuditoria>(
            new CommandDefinition(
                SqlObtenerAuditoriaPorId,
                new { auditoriaId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : Auditoria.Reconstruir(
                fila.AuditoriaId,
                fila.AuditorId,
                fila.PlanControlId,
                fila.ResolucionId,
                fila.Tipo,
                fila.PeriodoDesde,
                fila.PeriodoHasta,
                fila.Opinion,
                fila.ArchivoInformeId);
    }

    /// <inheritdoc />
    public Task ActualizarInformeAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Auditoria auditoria,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(auditoria);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarInformeAuditoria,
                new
                {
                    auditoriaId = auditoria.AuditoriaId,
                    periodoHasta = auditoria.PeriodoHasta,
                    opinion = auditoria.Opinion,
                    archivoInformeId = auditoria.ArchivoInformeId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarHallazgo(
        ITransaccionUnidadDeTrabajo transaccion,
        Hallazgo hallazgo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(hallazgo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarHallazgo,
                new
                {
                    hallazgoId = hallazgo.HallazgoId,
                    auditoriaId = hallazgo.AuditoriaId,
                    titulo = hallazgo.Titulo,
                    condicion = hallazgo.Condicion,
                    criterio = hallazgo.Criterio,
                    articuloId = hallazgo.ArticuloId,
                    riesgo = hallazgo.Riesgo,
                    recomendacion = hallazgo.Recomendacion,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarEvidencia(
        ITransaccionUnidadDeTrabajo transaccion,
        EvidenciaAuditoria evidencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(evidencia);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarEvidencia,
                new
                {
                    evidenciaId = evidencia.EvidenciaId,
                    hallazgoId = evidencia.HallazgoId,
                    archivoId = evidencia.ArchivoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Hallazgo>> ListarHallazgosPorAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaHallazgo>(
            transaccion,
            SqlListarHallazgosPorAuditoria,
            new { auditoriaId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => Hallazgo.Reconstruir(
                f.HallazgoId,
                f.AuditoriaId,
                f.Titulo,
                f.Condicion,
                f.Criterio,
                f.ArticuloId,
                f.Riesgo,
                f.Recomendacion))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EvidenciaAuditoria>> ListarEvidenciasPorAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaEvidencia>(
            transaccion,
            SqlListarEvidenciasPorAuditoria,
            new { auditoriaId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => EvidenciaAuditoria.Reconstruir(f.EvidenciaId, f.HallazgoId, f.ArchivoId))
            .ToArray();
    }

    /// <inheritdoc />
    public Task InsertarVerificacionPla(
        ITransaccionUnidadDeTrabajo transaccion,
        VerificacionIndependientePla verificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(verificacion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarVerificacionPla,
                new
                {
                    verificacionPlaId = verificacion.VerificacionPlaId,
                    auditoriaId = verificacion.AuditoriaId,
                    anio = verificacion.Anio,
                    conclusion = verificacion.Conclusion,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<VerificacionIndependientePla?> ObtenerVerificacionPlaPorAuditoria(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid auditoriaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaVerificacionPla>(
            new CommandDefinition(
                SqlObtenerVerificacionPlaPorAuditoria,
                new { auditoriaId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : VerificacionIndependientePla.Reconstruir(
                fila.VerificacionPlaId,
                fila.AuditoriaId,
                fila.Anio,
                fila.Conclusion);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArticuloNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid articuloId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExisteArticuloNorma,
            new { articuloId },
            ct).ConfigureAwait(false);

        return existe == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExisteArchivoDigital,
            new { archivoId },
            ct).ConfigureAwait(false);

        return existe == 1;
    }

    private sealed class FilaAuditor
    {
        public Guid AuditorId { get; init; }

        public Guid PersonaId { get; init; }

        public string Tipo { get; init; } = string.Empty;

        public string RegistroCalificacionSeps { get; init; } = string.Empty;
    }

    private sealed class FilaPlanTrabajo
    {
        public Guid PlanControlId { get; init; }

        public int Anio { get; init; }

        public string Actividades { get; init; } = string.Empty;

        public Guid? ResolucionId { get; init; }
    }

    private sealed class FilaAuditoria
    {
        public Guid AuditoriaId { get; init; }

        public Guid AuditorId { get; init; }

        public Guid? PlanControlId { get; init; }

        public Guid? ResolucionId { get; init; }

        public string Tipo { get; init; } = string.Empty;

        public DateOnly PeriodoDesde { get; init; }

        public DateOnly? PeriodoHasta { get; init; }

        public string? Opinion { get; init; }

        public Guid? ArchivoInformeId { get; init; }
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

    private sealed class FilaEvidencia
    {
        public Guid EvidenciaId { get; init; }

        public Guid HallazgoId { get; init; }

        public Guid? ArchivoId { get; init; }
    }

    private sealed class FilaVerificacionPla
    {
        public Guid VerificacionPlaId { get; init; }

        public Guid AuditoriaId { get; init; }

        public int Anio { get; init; }

        public string Conclusion { get; init; } = string.Empty;
    }
}
