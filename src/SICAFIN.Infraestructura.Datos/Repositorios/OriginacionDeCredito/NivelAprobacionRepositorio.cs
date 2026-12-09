using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="NivelAprobacion"/>
/// (<c>cre_nivel_aprobacion</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>, <c>ADR-035</c>).
/// </summary>
public sealed class NivelAprobacionRepositorio : INivelAprobacionRepositorio
{
    public NivelAprobacionRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<NivelAprobacion>> ListarPorVersion(
        ITransaccionUnidadDeTrabajo tx,
        Guid versionManualId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT nivel_id AS NivelId,
                   version_manual_id AS VersionManualId,
                   monto_desde AS MontoDesdeCentavos,
                   monto_hasta AS MontoHastaCentavos,
                   riesgo_max AS RiesgoMax,
                   organo_id AS OrganoId,
                   firmas_requeridas AS FirmasRequeridas,
                   registrado_en AS RegistradoEn
            FROM cre_nivel_aprobacion
            WHERE version_manual_id = @versionManualId
            ORDER BY monto_desde ASC, firmas_requeridas ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaNivelAprobacion>(new CommandDefinition(
            sql,
            new { versionManualId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas.Select(static f =>
        {
            var riesgo = NivelAprobacion.ParsearRiesgo(f.RiesgoMax);
            var registradoEn = DateTimeOffset.Parse(f.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            return NivelAprobacion.Rehidratar(
                f.NivelId,
                f.VersionManualId,
                f.MontoDesdeCentavos,
                f.MontoHastaCentavos,
                riesgo.EsExito ? riesgo.Valor : NivelRiesgoAprobacion.Bajo,
                f.OrganoId,
                f.FirmasRequeridas,
                registradoEn);
        }).ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarLote(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<NivelAprobacion> niveles,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(niveles);

        if (niveles.Count == 0)
        {
            return;
        }

        const string sql = """
            INSERT INTO cre_nivel_aprobacion (
                nivel_id,
                version_manual_id,
                monto_desde,
                monto_hasta,
                riesgo_max,
                organo_id,
                firmas_requeridas,
                registrado_en)
            VALUES (
                @nivelId,
                @versionManualId,
                @montoDesde,
                @montoHasta,
                @riesgoMax,
                @organoId,
                @firmasRequeridas,
                @registradoEn);
            """;

        foreach (var nivel in niveles)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    nivelId = nivel.NivelId,
                    versionManualId = nivel.VersionManualId,
                    montoDesde = nivel.MontoDesde.Centavos,
                    montoHasta = nivel.MontoHasta?.Centavos,
                    riesgoMax = nivel.RiesgoComoTexto(),
                    organoId = nivel.OrganoId,
                    firmasRequeridas = nivel.FirmasRequeridas,
                    registradoEn = nivel.RegistradoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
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
}
