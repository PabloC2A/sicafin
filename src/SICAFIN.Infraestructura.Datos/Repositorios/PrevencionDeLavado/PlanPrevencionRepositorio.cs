using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>pla_plan_anual_pla</c>, <c>pla_capacitacion_pla</c>
/// y <c>pla_asistencia_capacitacion</c> (<c>SCRUM-112 / CU-D11.5</c>, <c>ADR-035</c>).
/// </summary>
public sealed class PlanPrevencionRepositorio : IPlanPrevencionRepositorio
{
    private const string SqlObtenerPlanPorId = """
        SELECT plan_pla_id AS PlanPlaId,
               anio AS Anio,
               oficial_id AS OficialId,
               resolucion_aprobacion_id AS ResolucionAprobacionIdTexto,
               archivo_informe_anual_id AS ArchivoInformeAnualIdTexto
        FROM pla_plan_anual_pla
        WHERE plan_pla_id = @planPlaId
        LIMIT 1;
        """;

    private const string SqlObtenerPlanPorAnio = """
        SELECT plan_pla_id AS PlanPlaId,
               anio AS Anio,
               oficial_id AS OficialId,
               resolucion_aprobacion_id AS ResolucionAprobacionIdTexto,
               archivo_informe_anual_id AS ArchivoInformeAnualIdTexto
        FROM pla_plan_anual_pla
        WHERE anio = @anio
        ORDER BY plan_pla_id DESC
        LIMIT 1;
        """;

    private const string SqlListarPlanes = """
        SELECT plan_pla_id AS PlanPlaId,
               anio AS Anio,
               oficial_id AS OficialId,
               resolucion_aprobacion_id AS ResolucionAprobacionIdTexto,
               archivo_informe_anual_id AS ArchivoInformeAnualIdTexto
        FROM pla_plan_anual_pla
        WHERE (@anio IS NULL OR anio = @anio)
        ORDER BY anio DESC, plan_pla_id DESC
        LIMIT @limite;
        """;

    private const string SqlInsertarPlan = """
        INSERT INTO pla_plan_anual_pla (
            plan_pla_id,
            anio,
            oficial_id,
            resolucion_aprobacion_id,
            archivo_informe_anual_id
        ) VALUES (
            @planPlaId,
            @anio,
            @oficialId,
            @resolucionAprobacionId,
            @archivoInformeAnualId
        );
        """;

    private const string SqlInsertarCapacitacion = """
        INSERT INTO pla_capacitacion_pla (
            capacitacion_id,
            plan_pla_id,
            tema,
            fecha,
            horas
        ) VALUES (
            @capacitacionId,
            @planPlaId,
            @tema,
            @fecha,
            @horas
        );
        """;

    private const string SqlInsertarAsistencia = """
        INSERT INTO pla_asistencia_capacitacion (
            capacitacion_id,
            contraparte_id,
            aprobada
        ) VALUES (
            @capacitacionId,
            @contraparteId,
            @aprobada
        );
        """;

    private const string SqlListarCapacitacionesPorPlan = """
        SELECT capacitacion_id AS CapacitacionId,
               plan_pla_id AS PlanPlaId,
               tema AS Tema,
               fecha AS FechaTexto,
               horas AS Horas
        FROM pla_capacitacion_pla
        WHERE plan_pla_id = @planPlaId
        ORDER BY fecha ASC, capacitacion_id ASC;
        """;

    private const string SqlListarAsistenciasPorPlan = """
        SELECT a.capacitacion_id AS CapacitacionId,
               a.contraparte_id AS ContraparteId,
               a.aprobada AS Aprobada
        FROM pla_asistencia_capacitacion a
        JOIN pla_capacitacion_pla c ON c.capacitacion_id = a.capacitacion_id
        WHERE c.plan_pla_id = @planPlaId
        ORDER BY a.capacitacion_id ASC, a.contraparte_id ASC;
        """;

    private const string SqlFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE cerrada_en IS NULL
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlFechaUltimaRevisionManualPla = """
        SELECT COALESCE(vm.fecha_ultima_revision, vm.vigente_desde)
        FROM pla_version_manual vm
        JOIN pla_manual_interno m ON m.manual_id = vm.manual_id
        WHERE m.tipo = 'PLA'
        ORDER BY vm.version DESC, vm.vigente_desde DESC
        LIMIT 1;
        """;

    private const string SqlExisteResolucion = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM gob_resolucion_organo
            WHERE resolucion_id = @resolucionId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExisteContraparte = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM pla_contraparte
            WHERE contraparte_id = @contraparteId
        ) THEN 1 ELSE 0 END;
        """;

    public PlanPrevencionRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    public async Task<PlanAnualPla?> ObtenerPlanPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planPlaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPlan>(
            transaccion,
            SqlObtenerPlanPorId,
            new { planPlaId },
            ct).ConfigureAwait(false);

        return MapearPlan(fila);
    }

    public async Task<PlanAnualPla?> ObtenerPlanPorAnio(
        ITransaccionUnidadDeTrabajo transaccion,
        int anio,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPlan>(
            transaccion,
            SqlObtenerPlanPorAnio,
            new { anio },
            ct).ConfigureAwait(false);

        return MapearPlan(fila);
    }

    public async Task<IReadOnlyList<PlanAnualPla>> ListarPlanes(
        ITransaccionUnidadDeTrabajo transaccion,
        int? anio,
        int limite,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var tope = Math.Clamp(limite, 1, 500);
        var filas = await transaccion.Conexion.QueryAsync<FilaPlan>(
            new CommandDefinition(
                SqlListarPlanes,
                new { anio, limite = tope },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return filas.Select(f => MapearPlan(f)!).ToArray();
    }

    public Task InsertarPlan(
        ITransaccionUnidadDeTrabajo transaccion,
        PlanAnualPla plan,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(plan);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarPlan,
                new
                {
                    planPlaId = plan.PlanPlaId,
                    anio = plan.Anio,
                    oficialId = plan.OficialId,
                    resolucionAprobacionId = FormatearGuid(plan.ResolucionAprobacionId),
                    archivoInformeAnualId = FormatearGuid(plan.ArchivoInformeAnualId),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    public async Task InsertarCapacitacion(
        ITransaccionUnidadDeTrabajo transaccion,
        CapacitacionPla capacitacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(capacitacion);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarCapacitacion,
                new
                {
                    capacitacionId = capacitacion.CapacitacionId,
                    planPlaId = capacitacion.PlanPlaId,
                    tema = capacitacion.Tema,
                    fecha = capacitacion.Fecha,
                    horas = capacitacion.Horas,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        foreach (var asistente in capacitacion.Asistentes)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarAsistencia,
                    new
                    {
                        capacitacionId = asistente.CapacitacionId,
                        contraparteId = asistente.ContraparteId,
                        aprobada = asistente.Aprobada ? 1 : 0,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<CapacitacionPla>> ListarCapacitacionesPorPlan(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid planPlaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var capacitaciones = (await transaccion.Conexion.QueryAsync<FilaCapacitacion>(
            new CommandDefinition(
                SqlListarCapacitacionesPorPlan,
                new { planPlaId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        if (capacitaciones.Length == 0)
        {
            return [];
        }

        var asistencias = await transaccion.Conexion.QueryAsync<FilaAsistencia>(
            new CommandDefinition(
                SqlListarAsistenciasPorPlan,
                new { planPlaId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var porCapacitacion = asistencias
            .GroupBy(static a => a.CapacitacionId)
            .ToDictionary(
                static g => g.Key,
                static g => (IReadOnlyList<AsistenciaCapacitacion>)g
                    .Select(static a => AsistenciaCapacitacion.Reconstruir(a.CapacitacionId, a.ContraparteId, a.Aprobada == 1L))
                    .ToArray());

        return capacitaciones.Select(c => CapacitacionPla.Reconstruir(
            c.CapacitacionId,
            c.PlanPlaId,
            c.Tema,
            DateOnly.ParseExact(c.FechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            checked((int)c.Horas),
            porCapacitacion.TryGetValue(c.CapacitacionId, out var lista) ? lista : [])).ToArray();
    }

    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlFechaOperativaAbierta,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public async Task<DateOnly?> ObtenerFechaUltimaRevisionManualPla(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlFechaUltimaRevisionManualPla,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public async Task<bool> ExisteResolucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteResolucion,
            new { resolucionId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    public async Task<bool> ExisteContraparte(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid contraparteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteContraparte,
            new { contraparteId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    private static PlanAnualPla? MapearPlan(FilaPlan? fila) =>
        fila is null
            ? null
            : PlanAnualPla.Reconstruir(
                fila.PlanPlaId,
                checked((int)fila.Anio),
                fila.OficialId,
                ParsearGuidOpcional(fila.ResolucionAprobacionIdTexto),
                ParsearGuidOpcional(fila.ArchivoInformeAnualIdTexto));

    private static Guid? ParsearGuidOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : Guid.ParseExact(texto.Trim(), "D");

    private static string? FormatearGuid(Guid? valor) =>
        valor?.ToString("D", CultureInfo.InvariantCulture);

    private sealed class FilaPlan
    {
        public Guid PlanPlaId { get; init; }
        public long Anio { get; init; }
        public Guid OficialId { get; init; }
        public string? ResolucionAprobacionIdTexto { get; init; }
        public string? ArchivoInformeAnualIdTexto { get; init; }
    }

    private sealed class FilaCapacitacion
    {
        public Guid CapacitacionId { get; init; }
        public Guid PlanPlaId { get; init; }
        public string Tema { get; init; } = string.Empty;
        public string FechaTexto { get; init; } = string.Empty;
        public long Horas { get; init; }
    }

    private sealed class FilaAsistencia
    {
        public Guid CapacitacionId { get; init; }
        public Guid ContraparteId { get; init; }
        public long Aprobada { get; init; }
    }
}
