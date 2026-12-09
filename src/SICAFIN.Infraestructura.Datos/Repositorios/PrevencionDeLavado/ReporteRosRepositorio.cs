using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>pla_reporte_ros</c>
/// (<c>CU-D11.3</c>, <c>SCRUM-91</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ReporteRosRepositorio : IReporteRosRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO pla_reporte_ros (
            ros_id,
            alerta_lavado_id,
            fecha_conocimiento,
            fecha_envio,
            numero_uafe,
            oficial_id,
            sesion_comite_id,
            reporte_emitido_id
        ) VALUES (
            @rosId,
            @alertaLavadoId,
            @fechaConocimiento,
            @fechaEnvio,
            @numeroUafe,
            @oficialId,
            @sesionComiteId,
            @reporteEmitidoId
        );
        """;

    private const string SqlObtenerPorId = """
        SELECT ros_id AS RosId,
               alerta_lavado_id AS AlertaLavadoId,
               fecha_conocimiento AS FechaConocimiento,
               fecha_envio AS FechaEnvioTexto,
               numero_uafe AS NumeroUafe,
               oficial_id AS OficialId,
               sesion_comite_id AS SesionComiteIdTexto,
               reporte_emitido_id AS ReporteEmitidoIdTexto
        FROM pla_reporte_ros
        WHERE ros_id = @rosId
        LIMIT 1;
        """;

    private const string SqlObtenerPorAlertaId = """
        SELECT ros_id AS RosId,
               alerta_lavado_id AS AlertaLavadoId,
               fecha_conocimiento AS FechaConocimiento,
               fecha_envio AS FechaEnvioTexto,
               numero_uafe AS NumeroUafe,
               oficial_id AS OficialId,
               sesion_comite_id AS SesionComiteIdTexto,
               reporte_emitido_id AS ReporteEmitidoIdTexto
        FROM pla_reporte_ros
        WHERE alerta_lavado_id = @alertaLavadoId
        LIMIT 1;
        """;

    // Actualiza únicamente columnas mutables de constancia manual (respeta trg_pla_reporte_ros__solo_insercion).
    private const string SqlRegistrarEnvioManual = """
        UPDATE pla_reporte_ros
        SET fecha_envio = @fechaEnvio,
            numero_uafe = @numeroUafe,
            sesion_comite_id = @sesionComiteId
        WHERE ros_id = @rosId;
        """;

    private const string SqlListar = """
        SELECT ros_id AS RosId,
               alerta_lavado_id AS AlertaLavadoId,
               fecha_conocimiento AS FechaConocimiento,
               fecha_envio AS FechaEnvioTexto,
               numero_uafe AS NumeroUafe,
               oficial_id AS OficialId,
               sesion_comite_id AS SesionComiteIdTexto,
               reporte_emitido_id AS ReporteEmitidoIdTexto
        FROM pla_reporte_ros
        WHERE (@soloPendientes IS NULL
               OR (@soloPendientes = 1 AND fecha_envio IS NULL)
               OR (@soloPendientes = 0 AND fecha_envio IS NOT NULL))
        ORDER BY fecha_conocimiento DESC, ros_id DESC
        LIMIT @limite;
        """;

    private const string SqlExisteSesionComite = """
        SELECT COUNT(1)
        FROM gob_sesion s
        JOIN gob_organo o ON o.organo_id = s.organo_id
        WHERE s.sesion_id = @sesionComiteId
          AND o.tipo = 'CUMPLIMIENTO'
          AND s.quorum = 1;
        """;

    private const string SqlExisteSenalAlerta = """
        SELECT COUNT(1)
        FROM pla_senal_alerta
        WHERE senal_id = @senalId;
        """;

    private const string SqlObtenerPrimeraSenalAlerta = """
        SELECT senal_id
        FROM pla_senal_alerta
        ORDER BY codigo ASC, senal_id ASC
        LIMIT 1;
        """;

    public ReporteRosRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReporteRos reporte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(reporte);

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                rosId = reporte.RosId,
                alertaLavadoId = reporte.AlertaLavadoId,
                fechaConocimiento = reporte.FechaConocimiento,
                fechaEnvio = reporte.FechaEnvio?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                numeroUafe = reporte.NumeroUafe,
                oficialId = reporte.OficialId,
                sesionComiteId = reporte.SesionComiteId?.ToString("D", CultureInfo.InvariantCulture),
                reporteEmitidoId = reporte.ReporteEmitidoId?.ToString("D", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<ReporteRos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid rosId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaReporteRos>(
            tx,
            SqlObtenerPorId,
            new { rosId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<ReporteRos?> ObtenerPorAlertaId(
        ITransaccionUnidadDeTrabajo tx,
        Guid alertaLavadoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaReporteRos>(
            tx,
            SqlObtenerPorAlertaId,
            new { alertaLavadoId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<bool> RegistrarEnvioManual(
        ITransaccionUnidadDeTrabajo tx,
        ReporteRos reporte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(reporte);

        var filas = await tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlRegistrarEnvioManual,
            new
            {
                rosId = reporte.RosId,
                fechaEnvio = reporte.FechaEnvio?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                numeroUafe = reporte.NumeroUafe,
                sesionComiteId = reporte.SesionComiteId?.ToString("D", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas > 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReporteRos>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        bool? soloPendientesEnvio = null,
        int limite = 200,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var limiteEfectivo = Math.Clamp(limite, 1, 500);
        int? soloPendientes = soloPendientesEnvio.HasValue ? (soloPendientesEnvio.Value ? 1 : 0) : null;
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaReporteRos>(
            tx,
            SqlListar,
            new { soloPendientes, limite = limiteEfectivo },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public async Task<bool> ExisteSesionComiteCumplimiento(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionComiteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var conteo = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            tx,
            SqlExisteSesionComite,
            new { sesionComiteId },
            ct).ConfigureAwait(false);

        return conteo > 0;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteSenalAlerta(
        ITransaccionUnidadDeTrabajo tx,
        Guid senalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var conteo = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            tx,
            SqlExisteSenalAlerta,
            new { senalId },
            ct).ConfigureAwait(false);

        return conteo > 0;
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerPrimeraSenalAlerta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlObtenerPrimeraSenalAlerta,
            parametros: null,
            ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT fecha
            FROM reg_feriado
            WHERE fecha >= @desde
              AND fecha <= @hasta
              AND vigente_desde <= @hasta
              AND (vigente_hasta IS NULL OR vigente_hasta >= @desde);
            """;

        var fechas = await ConsultaSql.ConsultarEnTransaccion<DateOnly>(
            tx,
            sql,
            new { desde, hasta },
            ct).ConfigureAwait(false);

        return new HashSet<DateOnly>(fechas);
    }

    private static ReporteRos Mapear(FilaReporteRos fila)
    {
        DateOnly? fechaEnvio = string.IsNullOrWhiteSpace(fila.FechaEnvioTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaEnvioTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        Guid? sesionComiteId = string.IsNullOrWhiteSpace(fila.SesionComiteIdTexto)
            ? null
            : Guid.ParseExact(fila.SesionComiteIdTexto, "D");
        Guid? reporteEmitidoId = string.IsNullOrWhiteSpace(fila.ReporteEmitidoIdTexto)
            ? null
            : Guid.ParseExact(fila.ReporteEmitidoIdTexto, "D");

        return ReporteRos.Reconstituir(
            fila.RosId,
            fila.AlertaLavadoId,
            fila.FechaConocimiento,
            fechaEnvio,
            fila.NumeroUafe,
            fila.OficialId,
            sesionComiteId,
            reporteEmitidoId);
    }

    private sealed class FilaReporteRos
    {
        public Guid RosId { get; init; }
        public Guid AlertaLavadoId { get; init; }
        public DateOnly FechaConocimiento { get; init; }
        public string? FechaEnvioTexto { get; init; }
        public string? NumeroUafe { get; init; }
        public Guid OficialId { get; init; }
        public string? SesionComiteIdTexto { get; init; }
        public string? ReporteEmitidoIdTexto { get; init; }
    }
}
