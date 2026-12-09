using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ManualCredito"/> (<c>pla_manual_interno</c> y
/// <c>pla_version_manual</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ManualCreditoRepositorio : IManualCreditoRepositorio
{
    public ManualCreditoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<ManualCredito?> ObtenerManualCredito(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlManual = """
            SELECT manual_id AS ManualId,
                   tipo AS Tipo
            FROM pla_manual_interno
            WHERE tipo = 'CREDITO'
            LIMIT 1;
            """;

        var filaManual = await tx.Conexion.QuerySingleOrDefaultAsync<FilaManual>(new CommandDefinition(
            sqlManual,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (filaManual is null)
        {
            return null;
        }

        const string sqlVersiones = """
            SELECT version_manual_id AS VersionManualId,
                   manual_id AS ManualId,
                   version AS Version,
                   resolucion_aprobacion_id AS ResolucionAprobacionId,
                   vigente_desde AS VigenteDesde,
                   fecha_ultima_revision AS FechaUltimaRevision,
                   fecha_envio_seps AS FechaEnvioSeps,
                   archivo_id AS ArchivoId
            FROM pla_version_manual
            WHERE manual_id = @manualId
            ORDER BY version ASC;
            """;

        var filasVersiones = (await tx.Conexion.QueryAsync<FilaVersionManual>(new CommandDefinition(
            sqlVersiones,
            new { manualId = filaManual.ManualId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        const string sqlNiveles = """
            SELECT n.nivel_id AS NivelId,
                   n.version_manual_id AS VersionManualId,
                   n.monto_desde AS MontoDesdeCentavos,
                   n.monto_hasta AS MontoHastaCentavos,
                   n.riesgo_max AS RiesgoMax,
                   n.organo_id AS OrganoId,
                   n.firmas_requeridas AS FirmasRequeridas,
                   n.registrado_en AS RegistradoEn
            FROM cre_nivel_aprobacion n
            JOIN pla_version_manual v ON v.version_manual_id = n.version_manual_id
            WHERE v.manual_id = @manualId
            ORDER BY n.monto_desde ASC, n.firmas_requeridas ASC;
            """;

        var filasNiveles = await tx.Conexion.QueryAsync<FilaNivelAprobacion>(new CommandDefinition(
            sqlNiveles,
            new { manualId = filaManual.ManualId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var nivelesPorVersion = filasNiveles
            .GroupBy(static f => f.VersionManualId)
            .ToDictionary(
                static g => g.Key,
                static g => g.Select(MapearNivel).ToArray());

        const string sqlCriterios = """
            SELECT c.criterio_id AS CriterioId,
                   c.producto_id AS ProductoId,
                   c.version_manual_id AS VersionManualId,
                   c.monto_desde AS MontoDesdeCentavos,
                   c.monto_hasta AS MontoHastaCentavos,
                   c.plazo_desde AS PlazoDesde,
                   c.plazo_hasta AS PlazoHasta,
                   c.tipo_garantia AS TipoGarantia,
                   c.destino AS Destino,
                   c.tasa_nominal_anual AS TasaNominalAnualMillonesimas,
                   c.registrado_en AS RegistradoEn
            FROM cre_criterio_tasa c
            JOIN pla_version_manual v ON v.version_manual_id = c.version_manual_id
            WHERE v.manual_id = @manualId
            ORDER BY c.monto_desde ASC, c.plazo_desde ASC, c.registrado_en DESC;
            """;

        var filasCriterios = await tx.Conexion.QueryAsync<FilaCriterioTasa>(new CommandDefinition(
            sqlCriterios,
            new { manualId = filaManual.ManualId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var criteriosPorVersion = filasCriterios
            .GroupBy(static f => f.VersionManualId)
            .ToDictionary(
                static g => g.Key,
                static g => g.Select(MapearCriterioTasa).ToArray());

        var versiones = filasVersiones
            .Select(v => VersionManualCredito.Rehidratar(
                v.VersionManualId,
                v.ManualId,
                v.Version,
                v.ResolucionAprobacionId,
                v.VigenteDesde,
                v.FechaUltimaRevision,
                v.FechaEnvioSeps,
                v.ArchivoId,
                nivelesPorVersion.TryGetValue(v.VersionManualId, out var niveles)
                    ? niveles
                    : [],
                criteriosPorVersion.TryGetValue(v.VersionManualId, out var criterios)
                    ? criterios
                    : []))
            .ToArray();

        return ManualCredito.Rehidratar(filaManual.ManualId, filaManual.Tipo, versiones);
    }

    /// <inheritdoc />
    public async Task InsertarManual(
        ITransaccionUnidadDeTrabajo tx,
        ManualCredito manual,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(manual);

        const string sql = """
            INSERT INTO pla_manual_interno (manual_id, tipo)
            VALUES (@manualId, @tipo);
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { manualId = manual.ManualId, tipo = manual.Tipo },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task InsertarVersion(
        ITransaccionUnidadDeTrabajo tx,
        VersionManualCredito version,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(version);

        const string sql = """
            INSERT INTO pla_version_manual (
                version_manual_id,
                manual_id,
                version,
                resolucion_aprobacion_id,
                vigente_desde,
                fecha_ultima_revision,
                fecha_envio_seps,
                archivo_id)
            VALUES (
                @versionManualId,
                @manualId,
                @version,
                @resolucionAprobacionId,
                @vigenteDesde,
                @fechaUltimaRevision,
                @fechaEnvioSeps,
                @archivoId);
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                versionManualId = version.VersionManualId,
                manualId = version.ManualId,
                version = version.Version,
                resolucionAprobacionId = version.ResolucionAprobacionId,
                vigenteDesde = FormatearFecha(version.VigenteDesde),
                fechaUltimaRevision = version.FechaUltimaRevision is { } rev ? FormatearFecha(rev) : null,
                fechaEnvioSeps = version.FechaEnvioSeps is { } env ? FormatearFecha(env) : null,
                archivoId = version.ArchivoId,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM gob_resolucion_organo r
                JOIN gob_sesion s ON s.sesion_id = r.sesion_id
                JOIN gob_organo o ON o.organo_id = s.organo_id
                WHERE r.resolucion_id = @resolucionId
                  AND o.tipo = 'DIRECTIVO'
                  AND s.clase <> 'INFORMATIVA'
                  AND s.quorum = 1
                  AND (
                      (o.es_unipersonal = 1 AND s.socios_habilitados = 1 AND s.presentes = 1)
                      OR (o.es_unipersonal = 0 AND s.presentes * 2 > s.socios_habilitados)
                  )
                  AND (
                      (r.votos_favor * 2 > s.presentes AND r.votos_favor > r.votos_contra)
                      OR (
                          o.es_unipersonal = 0
                          AND r.votos_favor > 0
                          AND r.votos_favor = r.votos_contra
                          AND (r.votos_favor + 1) * 2 > s.presentes
                          AND EXISTS (
                              SELECT 1
                              FROM aud_comando_procesado cp
                              WHERE cp.operacion = 'ADOPTAR_RESOLUCION'
                                AND cp.entidad_tabla = 'gob_resolucion_organo'
                                AND cp.registro_id = r.resolucion_id
                                AND CASE
                                      WHEN json_valid(cp.resultado_json) = 1
                                      THEN json_extract(cp.resultado_json, '$.votoDirimentePresidente')
                                      ELSE 0
                                    END = 1
                          )
                      )
                  )
                  AND r.materia IN ('CREDITO', 'REGLAMENTO')
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { resolucionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExistenOrganos(
        ITransaccionUnidadDeTrabajo tx,
        IEnumerable<Guid> organoIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(organoIds);

        var unicos = organoIds.Distinct().ToArray();
        if (unicos.Length == 0)
        {
            return true;
        }

        const string sql = """
            SELECT COUNT(*)
            FROM gob_organo
            WHERE organo_id IN @ids;
            """;

        var encontrados = await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { ids = unicos.Select(static id => id.ToString("D")).ToArray() },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return encontrados == unicos.Length;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT fecha_negocio
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fechaTexto = await tx.Conexion.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            sql,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return DateOnly.TryParse(fechaTexto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : null;
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerPoliticaRetencionDigital(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT politica_retencion_id
            FROM aud_politica_retencion
            WHERE soporte = 'DIGITAL'
            ORDER BY CASE tipo_registro
                         WHEN 'CONTABLE' THEN 0
                         WHEN 'PLA' THEN 1
                         ELSE 2
                     END
            LIMIT 1;
            """;

        var texto = await tx.Conexion.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            sql,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return Guid.TryParse(texto, out var id) ? id : null;
    }

    private static NivelAprobacion MapearNivel(FilaNivelAprobacion fila)
    {
        var riesgo = NivelAprobacion.ParsearRiesgo(fila.RiesgoMax);
        var riesgoValor = riesgo.EsExito ? riesgo.Valor : NivelRiesgoAprobacion.Bajo;
        var registradoEn = DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        return NivelAprobacion.Rehidratar(
            fila.NivelId,
            fila.VersionManualId,
            fila.MontoDesdeCentavos,
            fila.MontoHastaCentavos,
            riesgoValor,
            fila.OrganoId,
            fila.FirmasRequeridas,
            registradoEn);
    }

    private static CriterioTasa MapearCriterioTasa(FilaCriterioTasa fila)
    {
        var registradoEn = DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return CriterioTasa.Rehidratar(
            fila.CriterioId,
            fila.ProductoId,
            fila.VersionManualId,
            fila.MontoDesdeCentavos,
            fila.MontoHastaCentavos,
            fila.PlazoDesde,
            fila.PlazoHasta,
            fila.TipoGarantia,
            fila.Destino,
            fila.TasaNominalAnualMillonesimas,
            registradoEn);
    }

    private static string FormatearFecha(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed class FilaManual
    {
        public Guid ManualId { get; init; }
        public string Tipo { get; init; } = string.Empty;
    }

    private sealed class FilaVersionManual
    {
        public Guid VersionManualId { get; init; }
        public Guid ManualId { get; init; }
        public int Version { get; init; }
        public Guid ResolucionAprobacionId { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? FechaUltimaRevision { get; init; }
        public DateOnly? FechaEnvioSeps { get; init; }
        public Guid? ArchivoId { get; init; }
    }

    private sealed class FilaNivelAprobacion
    {
        public Guid NivelId { get; init; }
        public Guid VersionManualId { get; init; }
        public long MontoDesdeCentavos { get; init; }
        public long? MontoHastaCentavos { get; init; }
        public string RiesgoMax { get; init; } = string.Empty;
        public Guid OrganoId { get; init; }
        public int FirmasRequeridas { get; init; }
        public string RegistradoEn { get; init; } = string.Empty;
    }

    private sealed class FilaCriterioTasa
    {
        public Guid CriterioId { get; init; }
        public Guid ProductoId { get; init; }
        public Guid VersionManualId { get; init; }
        public long MontoDesdeCentavos { get; init; }
        public long? MontoHastaCentavos { get; init; }
        public int PlazoDesde { get; init; }
        public int? PlazoHasta { get; init; }
        public string TipoGarantia { get; init; } = string.Empty;
        public string Destino { get; init; } = string.Empty;
        public long TasaNominalAnualMillonesimas { get; init; }
        public string RegistradoEn { get; init; } = string.Empty;
    }
}
