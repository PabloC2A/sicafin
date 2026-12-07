using SICAFIN.Dominio.Credito;

namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>Proyección de lectura de un documento de crédito con metadatos de archivo digital.</summary>
public sealed record DocumentoExpedienteDetalle(
    Guid DocumentoCreditoId,
    Guid RequisitoDocumentalId,
    string TipoDocumento,
    Guid ArchivoId,
    string NombreArchivo,
    string HuellaSha256,
    long TamanoBytes,
    DateOnly Fecha);

/// <summary>
/// Puerto de persistencia para documentos habilitantes de crédito (<c>cre_documento_credito</c>;
/// <c>SCRUM-68</c>, <c>ADR-035</c>).
/// </summary>
public interface IDocumentoCreditoRepositorio
{
    /// <summary>Lista los documentos habilitantes adjuntados a un expediente en orden determinista.</summary>
    Task<IReadOnlyList<DocumentoCredito>> ListarPorExpedienteId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid expedienteCreditoId,
        CancellationToken ct = default);

    /// <summary>Lista los documentos habilitantes con metadatos de <c>cmp_archivo_digital</c>.</summary>
    Task<IReadOnlyList<DocumentoExpedienteDetalle>> ListarDetallePorExpedienteId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid expedienteCreditoId,
        CancellationToken ct = default);

    /// <summary>Inserta un documento habilitante inmutable dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        DocumentoCredito documento,
        CancellationToken ct = default);
}
