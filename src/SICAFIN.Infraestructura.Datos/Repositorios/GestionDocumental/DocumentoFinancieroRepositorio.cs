using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.GestionDocumental;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.GestionDocumental;

/// <summary>Repositorio Dapper/SQLite para <c>doc_documento_financiero</c>.</summary>
public sealed class DocumentoFinancieroRepositorio : IDocumentoFinancieroRepositorio
{
    private const string SqlSelect = """
        SELECT
            documento_id         AS DocumentoId,
            archivo_id           AS ArchivoId,
            categoria_financiera AS CategoriaFinanciera,
            origen               AS Origen,
            estado_ciclo         AS EstadoCiclo,
            documento_origen_id  AS DocumentoOrigenId,
            entidad_tipo         AS EntidadTipo,
            entidad_id           AS EntidadId,
            numero_documento     AS NumeroDocumento,
            plantilla_version    AS PlantillaVersion,
            registrado_por       AS RegistradoPor,
            registrado_en        AS RegistradoEn
        FROM doc_documento_financiero
        """;

    private readonly ConsultaSql _consulta;

    public DocumentoFinancieroRepositorio(ConsultaSql consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        _consulta = consulta;
    }

    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        DocumentoFinanciero documento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(documento);

        const string sql = """
            INSERT INTO doc_documento_financiero (
                documento_id, archivo_id, categoria_financiera, origen, estado_ciclo,
                documento_origen_id, entidad_tipo, entidad_id, numero_documento,
                plantilla_version, registrado_por, registrado_en
            ) VALUES (
                @DocumentoId, @ArchivoId, @CategoriaFinanciera, @Origen, @EstadoCiclo,
                @DocumentoOrigenId, @EntidadTipo, @EntidadId, @NumeroDocumento,
                @PlantillaVersion, @RegistradoPor, @RegistradoEn
            );
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                DocumentoId = documento.DocumentoId.ToString("D"),
                ArchivoId = documento.ArchivoId.ToString("D"),
                CategoriaFinanciera = DocumentoFinanciero.CategoriaASql(documento.Categoria),
                Origen = DocumentoFinanciero.OrigenASql(documento.Origen),
                EstadoCiclo = DocumentoFinanciero.EstadoCicloASql(documento.EstadoCiclo),
                DocumentoOrigenId = documento.DocumentoOrigenId?.ToString("D"),
                EntidadTipo = DocumentoFinanciero.EntidadASql(documento.EntidadTipo),
                EntidadId = documento.EntidadId.ToString("D"),
                documento.NumeroDocumento,
                documento.PlantillaVersion,
                RegistradoPor = documento.RegistradoPor.ToString("D"),
                RegistradoEn = documento.RegistradoEn.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    public async Task<DocumentoFinanciero?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid documentoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDocumento>(
            tx,
            $"{SqlSelect} WHERE documento_id = @Id",
            new { Id = documentoId.ToString("D") },
            ct).ConfigureAwait(false);
        return fila is null ? null : Mapear(fila);
    }

    public async Task<DocumentoFinanciero?> ObtenerPorId(Guid documentoId, CancellationToken ct = default)
    {
        var fila = await _consulta.ConsultarUno<FilaDocumento>(
            $"{SqlSelect} WHERE documento_id = @Id",
            new { Id = documentoId.ToString("D") },
            ct).ConfigureAwait(false);
        return fila is null ? null : Mapear(fila);
    }

    public async Task<IReadOnlyList<DocumentoFinanciero>> ListarPorEntidad(
        EntidadDocumentoFinanciero entidadTipo,
        Guid entidadId,
        CancellationToken ct = default)
    {
        var filas = await _consulta.Consultar<FilaDocumento>(
            $"{SqlSelect} WHERE entidad_tipo = @EntidadTipo AND entidad_id = @EntidadId ORDER BY registrado_en DESC",
            new
            {
                EntidadTipo = DocumentoFinanciero.EntidadASql(entidadTipo),
                EntidadId = entidadId.ToString("D"),
            },
            ct).ConfigureAwait(false);
        return [.. filas.Select(Mapear)];
    }

    private static DocumentoFinanciero Mapear(FilaDocumento fila) =>
        DocumentoFinanciero.Reconstruir(
            Guid.Parse(fila.DocumentoId),
            Guid.Parse(fila.ArchivoId),
            DocumentoFinanciero.CategoriaDesdeSql(fila.CategoriaFinanciera),
            DocumentoFinanciero.OrigenDesdeSql(fila.Origen),
            DocumentoFinanciero.EstadoCicloDesdeSql(fila.EstadoCiclo),
            string.IsNullOrWhiteSpace(fila.DocumentoOrigenId) ? null : Guid.Parse(fila.DocumentoOrigenId),
            DocumentoFinanciero.EntidadDesdeSql(fila.EntidadTipo),
            Guid.Parse(fila.EntidadId),
            fila.NumeroDocumento,
            fila.PlantillaVersion,
            Guid.Parse(fila.RegistradoPor),
            DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));

    private sealed record FilaDocumento(
        string DocumentoId,
        string ArchivoId,
        string CategoriaFinanciera,
        string Origen,
        string EstadoCiclo,
        string? DocumentoOrigenId,
        string EntidadTipo,
        string EntidadId,
        string? NumeroDocumento,
        string? PlantillaVersion,
        string RegistradoPor,
        string RegistradoEn);
}
