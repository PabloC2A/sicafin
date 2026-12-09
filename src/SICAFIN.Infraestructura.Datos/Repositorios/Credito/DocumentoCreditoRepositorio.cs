using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para documentos habilitantes de crédito
/// (<c>cre_documento_credito</c>; <c>SCRUM-68</c>, <c>ADR-035</c>).
/// </summary>
public sealed class DocumentoCreditoRepositorio : IDocumentoCreditoRepositorio
{
    private const string SqlListarPorExpediente = """
        SELECT documento_credito_id AS DocumentoCreditoId,
               expediente_credito_id AS ExpedienteCreditoId,
               requisito_documental_id AS RequisitoDocumentalId,
               tipo AS Tipo,
               archivo_id AS ArchivoId,
               fecha AS Fecha
        FROM cre_documento_credito
        WHERE expediente_credito_id = @expedienteCreditoId
        ORDER BY fecha ASC, documento_credito_id ASC;
        """;

    private const string SqlListarDetallePorExpediente = """
        SELECT d.documento_credito_id AS DocumentoCreditoId,
               d.requisito_documental_id AS RequisitoDocumentalId,
               d.tipo AS TipoDocumento,
               a.archivo_id AS ArchivoId,
               a.nombre AS NombreArchivo,
               a.huella AS HuellaSha256,
               a.tamano_bytes AS TamanoBytes,
               d.fecha AS Fecha
        FROM cre_documento_credito d
        JOIN cmp_archivo_digital a ON a.archivo_id = d.archivo_id
        WHERE d.expediente_credito_id = @expedienteCreditoId
        ORDER BY d.fecha ASC, d.documento_credito_id ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO cre_documento_credito (
            documento_credito_id, expediente_credito_id, requisito_documental_id, tipo, archivo_id, fecha
        ) VALUES (
            @documentoCreditoId, @expedienteCreditoId, @requisitoDocumentalId, @tipo, @archivoId, @fecha
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public DocumentoCreditoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DocumentoCredito>> ListarPorExpedienteId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid expedienteCreditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaDocumento>(
            transaccion,
            SqlListarPorExpediente,
            new { expedienteCreditoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f =>
            {
                var tipo = DocumentoCredito.ParsearTipo(f.Tipo);
                if (tipo.EsFallo)
                {
                    throw new InvalidOperationException($"Tipo documental no reconocido en cre_documento_credito: {f.Tipo}");
                }

                return DocumentoCredito.Reconstruir(
                    f.DocumentoCreditoId,
                    f.ExpedienteCreditoId,
                    f.RequisitoDocumentalId,
                    tipo.Valor,
                    f.ArchivoId ?? Guid.Empty,
                    f.Fecha);
            })
            .ToArray();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<DocumentoExpedienteDetalle>> ListarDetallePorExpedienteId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid expedienteCreditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return ConsultaSql.ConsultarEnTransaccion<DocumentoExpedienteDetalle>(
            transaccion,
            SqlListarDetallePorExpediente,
            new { expedienteCreditoId },
            ct);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        DocumentoCredito documento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(documento);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    documentoCreditoId = documento.DocumentoCreditoId,
                    expedienteCreditoId = documento.ExpedienteCreditoId,
                    requisitoDocumentalId = documento.RequisitoDocumentalId,
                    tipo = documento.TipoComoTexto(),
                    archivoId = documento.ArchivoId,
                    fecha = documento.Fecha,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed class FilaDocumento
    {
        public Guid DocumentoCreditoId { get; init; }
        public Guid ExpedienteCreditoId { get; init; }
        public Guid RequisitoDocumentalId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public Guid? ArchivoId { get; init; }
        public DateOnly Fecha { get; init; }
    }
}
