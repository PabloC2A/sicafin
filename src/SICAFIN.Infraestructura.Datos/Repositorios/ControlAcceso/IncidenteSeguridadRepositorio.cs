using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="IncidenteSeguridad"/>
/// (<c>aud_incidente_seguridad</c>, <c>aud_evidencia_incidente</c>).
/// </summary>
public sealed class IncidenteSeguridadRepositorio : IIncidenteSeguridadRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT incidente_id AS IncidenteId,
               detectado AS DetectadoUtc,
               fecha_conocimiento AS FechaConocimientoUtc,
               tipo AS Tipo,
               afecta_datos_personales AS AfectaDatosPersonales,
               titulares_afectados AS TitularesAfectados,
               notificado_autoridad AS NotificadoAutoridadUtc,
               notificado_seps AS NotificadoSepsUtc,
               notificado_csirt AS NotificadoCsirtUtc,
               notificado_titulares AS NotificadoTitularesUtc,
               notificado_desde_encargado AS NotificadoDesdeEncargadoUtc,
               riesgo_improbable AS RiesgoImprobable,
               justificacion_riesgo AS JustificacionRiesgo,
               medidas AS Medidas,
               medidas_correctivas AS MedidasCorrectivas,
               cerrado AS Cerrado
        FROM aud_incidente_seguridad
        WHERE incidente_id = @incidenteId
        LIMIT 1;
        """;

    private const string SqlListar = """
        SELECT incidente_id AS IncidenteId,
               detectado AS DetectadoUtc,
               fecha_conocimiento AS FechaConocimientoUtc,
               tipo AS Tipo,
               afecta_datos_personales AS AfectaDatosPersonales,
               titulares_afectados AS TitularesAfectados,
               notificado_autoridad AS NotificadoAutoridadUtc,
               notificado_seps AS NotificadoSepsUtc,
               notificado_csirt AS NotificadoCsirtUtc,
               notificado_titulares AS NotificadoTitularesUtc,
               notificado_desde_encargado AS NotificadoDesdeEncargadoUtc,
               riesgo_improbable AS RiesgoImprobable,
               justificacion_riesgo AS JustificacionRiesgo,
               medidas AS Medidas,
               medidas_correctivas AS MedidasCorrectivas,
               cerrado AS Cerrado
        FROM aud_incidente_seguridad
        WHERE (@soloDatosPersonales IS NULL OR afecta_datos_personales = @soloDatosPersonales)
        ORDER BY detectado DESC, incidente_id DESC
        LIMIT 500;
        """;

    private const string SqlListarEvidencias = """
        SELECT archivo_id
        FROM aud_evidencia_incidente
        WHERE incidente_id = @incidenteId
          AND archivo_id IS NOT NULL
        ORDER BY evidencia_id ASC;
        """;

    private const string SqlArchivoExiste = """
        SELECT EXISTS (
            SELECT 1
            FROM cmp_archivo_digital
            WHERE archivo_id = @archivoId
        );
        """;

    private const string SqlInsertar = """
        INSERT INTO aud_incidente_seguridad (
            incidente_id,
            detectado,
            fecha_conocimiento,
            tipo,
            afecta_datos_personales,
            titulares_afectados,
            notificado_autoridad,
            notificado_seps,
            notificado_csirt,
            notificado_titulares,
            notificado_desde_encargado,
            riesgo_improbable,
            justificacion_riesgo,
            medidas,
            medidas_correctivas,
            cerrado
        ) VALUES (
            @incidenteId,
            @detectado,
            @fechaConocimiento,
            @tipo,
            @afectaDatosPersonales,
            @titularesAfectados,
            @notificadoAutoridad,
            @notificadoSeps,
            @notificadoCsirt,
            @notificadoTitulares,
            @notificadoDesdeEncargado,
            @riesgoImprobable,
            @justificacionRiesgo,
            @medidas,
            @medidasCorrectivas,
            @cerrado
        );
        """;

    private const string SqlInsertarEvidencia = """
        INSERT INTO aud_evidencia_incidente (incidente_id, evidencia_id, archivo_id)
        VALUES (@incidenteId, @evidenciaId, @archivoId);
        """;

    private const string SqlActualizarGestion = """
        UPDATE aud_incidente_seguridad
        SET fecha_conocimiento = @fechaConocimiento,
            notificado_autoridad = @notificadoAutoridad,
            notificado_seps = @notificadoSeps,
            notificado_csirt = @notificadoCsirt,
            notificado_titulares = @notificadoTitulares,
            notificado_desde_encargado = @notificadoDesdeEncargado,
            riesgo_improbable = @riesgoImprobable,
            justificacion_riesgo = @justificacionRiesgo,
            medidas = @medidas,
            medidas_correctivas = @medidasCorrectivas,
            cerrado = @cerrado
        WHERE incidente_id = @incidenteId;
        """;

    private const string SqlListarFeriadosVigentes = """
        SELECT DISTINCT fecha
        FROM reg_feriado
        WHERE fecha >= @desde
          AND fecha <= @hasta
          AND vigente_desde <= fecha
          AND (vigente_hasta IS NULL OR vigente_hasta >= fecha)
        ORDER BY fecha ASC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public IncidenteSeguridadRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<IncidenteSeguridad?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid incidenteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaIncidente>(new CommandDefinition(
            SqlObtenerPorId,
            new { incidenteId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Materializar(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IncidenteSeguridad>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        bool? soloDatosPersonales = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        int? filtro = soloDatosPersonales.HasValue ? (soloDatosPersonales.Value ? 1 : 0) : null;
        var filas = await transaccion.Conexion.QueryAsync<FilaIncidente>(new CommandDefinition(
            SqlListar,
            new { soloDatosPersonales = filtro },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Materializar)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListarEvidenciasArchivoId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid incidenteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<Guid>(new CommandDefinition(
            SqlListarEvidencias,
            new { incidenteId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas];
    }

    /// <inheritdoc />
    public async Task<bool> ArchivoDigitalExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            SqlArchivoExiste,
            new { archivoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        IncidenteSeguridad incidente,
        IReadOnlyList<Guid>? archivoEvidenciaIds = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(incidente);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                incidenteId = incidente.IncidenteId,
                detectado = incidente.DetectadoUtc,
                fechaConocimiento = incidente.FechaConocimientoUtc,
                tipo = incidente.TipoComoTexto(),
                afectaDatosPersonales = incidente.AfectaDatosPersonales ? 1 : 0,
                titularesAfectados = incidente.TitularesAfectados,
                notificadoAutoridad = incidente.NotificadoAutoridadUtc,
                notificadoSeps = incidente.NotificadoSepsUtc,
                notificadoCsirt = incidente.NotificadoCsirtUtc,
                notificadoTitulares = incidente.NotificadoTitularesUtc,
                notificadoDesdeEncargado = incidente.NotificadoDesdeEncargadoUtc,
                riesgoImprobable = incidente.RiesgoImprobable ? 1 : 0,
                justificacionRiesgo = incidente.JustificacionRiesgo,
                medidas = incidente.MedidasContencion,
                medidasCorrectivas = incidente.MedidasCorrectivas,
                cerrado = incidente.Cerrado ? 1 : 0,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        await InsertarEvidenciasAsync(transaccion, incidente.IncidenteId, archivoEvidenciaIds, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarGestion(
        ITransaccionUnidadDeTrabajo transaccion,
        IncidenteSeguridad incidente,
        IReadOnlyList<Guid>? nuevosArchivoEvidenciaIds = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(incidente);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarGestion,
            new
            {
                incidenteId = incidente.IncidenteId,
                fechaConocimiento = incidente.FechaConocimientoUtc,
                notificadoAutoridad = incidente.NotificadoAutoridadUtc,
                notificadoSeps = incidente.NotificadoSepsUtc,
                notificadoCsirt = incidente.NotificadoCsirtUtc,
                notificadoTitulares = incidente.NotificadoTitularesUtc,
                notificadoDesdeEncargado = incidente.NotificadoDesdeEncargadoUtc,
                riesgoImprobable = incidente.RiesgoImprobable ? 1 : 0,
                justificacionRiesgo = incidente.JustificacionRiesgo,
                medidas = incidente.MedidasContencion,
                medidasCorrectivas = incidente.MedidasCorrectivas,
                cerrado = incidente.Cerrado ? 1 : 0,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        await InsertarEvidenciasAsync(transaccion, incidente.IncidenteId, nuevosArchivoEvidenciaIds, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<DateOnly>(new CommandDefinition(
            SqlListarFeriadosVigentes,
            new { desde, hasta },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas];
    }

    private static async Task InsertarEvidenciasAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid incidenteId,
        IReadOnlyList<Guid>? archivoEvidenciaIds,
        CancellationToken ct)
    {
        if (archivoEvidenciaIds is null || archivoEvidenciaIds.Count == 0)
        {
            return;
        }

        foreach (var archivoId in archivoEvidenciaIds)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarEvidencia,
                new
                {
                    incidenteId,
                    evidenciaId = Guid.CreateVersion7(),
                    archivoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private static IncidenteSeguridad Materializar(FilaIncidente fila)
    {
        var tipoRes = IncidenteSeguridad.ParsearTipo(fila.Tipo);
        if (tipoRes.EsFallo)
        {
            throw new InvalidOperationException(
                $"Registro de aud_incidente_seguridad '{fila.IncidenteId:D}' contiene tipo inválido: '{fila.Tipo}'.");
        }

        return IncidenteSeguridad.Reconstruir(
            fila.IncidenteId,
            fila.DetectadoUtc,
            fila.FechaConocimientoUtc,
            tipoRes.Valor,
            fila.AfectaDatosPersonales != 0,
            checked((int)fila.TitularesAfectados),
            fila.NotificadoAutoridadUtc,
            fila.NotificadoSepsUtc,
            fila.NotificadoCsirtUtc,
            fila.NotificadoTitularesUtc,
            fila.NotificadoDesdeEncargadoUtc,
            fila.RiesgoImprobable != 0,
            fila.JustificacionRiesgo,
            fila.Medidas,
            fila.MedidasCorrectivas);
    }

    private sealed class FilaIncidente
    {
        public Guid IncidenteId { get; init; }
        public DateTimeOffset DetectadoUtc { get; init; }
        public DateTimeOffset? FechaConocimientoUtc { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public long AfectaDatosPersonales { get; init; }
        public long TitularesAfectados { get; init; }
        public DateTimeOffset? NotificadoAutoridadUtc { get; init; }
        public DateTimeOffset? NotificadoSepsUtc { get; init; }
        public DateTimeOffset? NotificadoCsirtUtc { get; init; }
        public DateTimeOffset? NotificadoTitularesUtc { get; init; }
        public DateTimeOffset? NotificadoDesdeEncargadoUtc { get; init; }
        public long RiesgoImprobable { get; init; }
        public string? JustificacionRiesgo { get; init; }
        public string Medidas { get; init; } = string.Empty;
        public string? MedidasCorrectivas { get; init; }
        public long Cerrado { get; init; }
    }
}
