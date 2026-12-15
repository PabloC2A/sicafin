using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.GestionDocumental;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.GestionDocumental;

/// <summary>Repositorio Dapper/SQLite para <c>doc_politica_institucional</c> y <c>doc_version_politica</c>.</summary>
public sealed class PoliticaInstitucionalRepositorio : IPoliticaInstitucionalRepositorio
{
    private const string SqlSelectPolitica = """
        SELECT
            politica_id AS PoliticaId,
            codigo      AS Codigo,
            ambito      AS Ambito,
            nombre      AS Nombre,
            estado      AS Estado
        FROM doc_politica_institucional
        """;

    private const string SqlSelectVersion = """
        SELECT
            version_politica_id AS VersionPoliticaId,
            politica_id         AS PoliticaId,
            numero_version      AS NumeroVersion,
            vigente_desde       AS VigenteDesde,
            vigente_hasta       AS VigenteHasta,
            autorizacion_id     AS AutorizacionId,
            archivo_id          AS ArchivoId,
            resumen_cambios     AS ResumenCambios,
            registrado_por      AS RegistradoPor,
            registrado_en       AS RegistradoEn
        FROM doc_version_politica
        """;

    private readonly ConsultaSql _consulta;

    public PoliticaInstitucionalRepositorio(ConsultaSql consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        _consulta = consulta;
    }

    public async Task InsertarPolitica(
        ITransaccionUnidadDeTrabajo tx,
        PoliticaInstitucional politica,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(politica);

        const string sql = """
            INSERT INTO doc_politica_institucional (
                politica_id, codigo, ambito, nombre, estado
            ) VALUES (
                @PoliticaId, @Codigo, @Ambito, @Nombre, @Estado
            );
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                PoliticaId = politica.PoliticaId.ToString("D"),
                politica.Codigo,
                Ambito = PoliticaInstitucional.AmbitoASql(politica.Ambito),
                politica.Nombre,
                Estado = PoliticaInstitucional.EstadoASql(politica.Estado),
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    public async Task InsertarVersion(
        ITransaccionUnidadDeTrabajo tx,
        VersionPoliticaInstitucional version,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(version);

        const string sql = """
            INSERT INTO doc_version_politica (
                version_politica_id, politica_id, numero_version, vigente_desde, vigente_hasta,
                autorizacion_id, archivo_id, resumen_cambios, registrado_por, registrado_en
            ) VALUES (
                @VersionPoliticaId, @PoliticaId, @NumeroVersion, @VigenteDesde, @VigenteHasta,
                @AutorizacionId, @ArchivoId, @ResumenCambios, @RegistradoPor, @RegistradoEn
            );
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                VersionPoliticaId = version.VersionPoliticaId.ToString("D"),
                PoliticaId = version.PoliticaId.ToString("D"),
                version.NumeroVersion,
                VigenteDesde = version.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = version.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                AutorizacionId = version.AutorizacionId?.ToString("D"),
                ArchivoId = version.ArchivoId?.ToString("D"),
                version.ResumenCambios,
                RegistradoPor = version.RegistradoPor.ToString("D"),
                RegistradoEn = version.RegistradoEn.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    public async Task<PoliticaInstitucional?> ObtenerPoliticaPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid politicaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPolitica>(
            tx,
            $"{SqlSelectPolitica} WHERE politica_id = @Id",
            new { Id = politicaId.ToString("D") },
            ct).ConfigureAwait(false);
        return fila is null ? null : MapearPolitica(fila);
    }

    public async Task<PoliticaInstitucional?> ObtenerPoliticaPorCodigo(string codigo, CancellationToken ct = default)
    {
        var fila = await _consulta.ConsultarUno<FilaPolitica>(
            $"{SqlSelectPolitica} WHERE codigo = @Codigo",
            new { Codigo = codigo.Trim().ToUpperInvariant() },
            ct).ConfigureAwait(false);
        return fila is null ? null : MapearPolitica(fila);
    }

    public async Task<int> ObtenerUltimoNumeroVersion(
        ITransaccionUnidadDeTrabajo tx,
        Guid politicaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        var comando = new CommandDefinition(
            "SELECT COALESCE(MAX(numero_version), 0) FROM doc_version_politica WHERE politica_id = @Id",
            new { Id = politicaId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct);
        return await tx.Conexion.ExecuteScalarAsync<int>(comando).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PoliticaInstitucional>> ListarPoliticas(
        AmbitoPolitica? ambito = null,
        CancellationToken ct = default)
    {
        if (!ambito.HasValue)
        {
            var filas = await _consulta.Consultar<FilaPolitica>(
                $"{SqlSelectPolitica} ORDER BY ambito ASC, codigo ASC",
                ct: ct).ConfigureAwait(false);
            return [.. filas.Select(MapearPolitica)];
        }

        var filasFiltradas = await _consulta.Consultar<FilaPolitica>(
            $"{SqlSelectPolitica} WHERE ambito = @Ambito ORDER BY codigo ASC",
            new { Ambito = PoliticaInstitucional.AmbitoASql(ambito.Value) },
            ct).ConfigureAwait(false);
        return [.. filasFiltradas.Select(MapearPolitica)];
    }

    public async Task<IReadOnlyList<VersionPoliticaInstitucional>> ListarVersiones(
        Guid politicaId,
        CancellationToken ct = default)
    {
        var filas = await _consulta.Consultar<FilaVersion>(
            $"{SqlSelectVersion} WHERE politica_id = @Id ORDER BY numero_version DESC",
            new { Id = politicaId.ToString("D") },
            ct).ConfigureAwait(false);
        return [.. filas.Select(MapearVersion)];
    }

    private static PoliticaInstitucional MapearPolitica(FilaPolitica fila) =>
        PoliticaInstitucional.Reconstruir(
            Guid.Parse(fila.PoliticaId),
            fila.Codigo,
            PoliticaInstitucional.AmbitoDesdeSql(fila.Ambito),
            fila.Nombre,
            PoliticaInstitucional.EstadoDesdeSql(fila.Estado));

    private static VersionPoliticaInstitucional MapearVersion(FilaVersion fila) =>
        VersionPoliticaInstitucional.Reconstruir(
            Guid.Parse(fila.VersionPoliticaId),
            Guid.Parse(fila.PoliticaId),
            fila.NumeroVersion,
            DateOnly.ParseExact(fila.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.VigenteHasta)
                ? null
                : DateOnly.ParseExact(fila.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.AutorizacionId) ? null : Guid.Parse(fila.AutorizacionId),
            string.IsNullOrWhiteSpace(fila.ArchivoId) ? null : Guid.Parse(fila.ArchivoId),
            fila.ResumenCambios,
            Guid.Parse(fila.RegistradoPor),
            DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));

    private sealed record FilaPolitica(
        string PoliticaId,
        string Codigo,
        string Ambito,
        string Nombre,
        string Estado);

    private sealed record FilaVersion(
        string VersionPoliticaId,
        string PoliticaId,
        int NumeroVersion,
        string VigenteDesde,
        string? VigenteHasta,
        string? AutorizacionId,
        string? ArchivoId,
        string? ResumenCambios,
        string RegistradoPor,
        string RegistradoEn);
}
