using SICAFIN.Dominio.GestionDocumental;

namespace SICAFIN.Aplicacion.Puertos.GestionDocumental;

/// <summary>Puerto de persistencia para el ciclo de vida documental financiero (<c>doc_documento_financiero</c>).</summary>
public interface IDocumentoFinancieroRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo tx, DocumentoFinanciero documento, CancellationToken ct = default);

    Task<DocumentoFinanciero?> ObtenerPorId(ITransaccionUnidadDeTrabajo tx, Guid documentoId, CancellationToken ct = default);

    Task<DocumentoFinanciero?> ObtenerPorId(Guid documentoId, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentoFinanciero>> ListarPorEntidad(
        EntidadDocumentoFinanciero entidadTipo,
        Guid entidadId,
        CancellationToken ct = default);
}
