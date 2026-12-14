using SICAFIN.Dominio.GestionDocumental;

namespace SICAFIN.Aplicacion.Puertos.GestionDocumental;

/// <summary>Puerto de persistencia para políticas institucionales y sus versiones (<c>doc_politica_institucional</c>, <c>doc_version_politica</c>).</summary>
public interface IPoliticaInstitucionalRepositorio
{
    Task InsertarPolitica(ITransaccionUnidadDeTrabajo tx, PoliticaInstitucional politica, CancellationToken ct = default);

    Task InsertarVersion(ITransaccionUnidadDeTrabajo tx, VersionPoliticaInstitucional version, CancellationToken ct = default);

    Task<PoliticaInstitucional?> ObtenerPoliticaPorId(ITransaccionUnidadDeTrabajo tx, Guid politicaId, CancellationToken ct = default);

    Task<PoliticaInstitucional?> ObtenerPoliticaPorCodigo(string codigo, CancellationToken ct = default);

    Task<int> ObtenerUltimoNumeroVersion(ITransaccionUnidadDeTrabajo tx, Guid politicaId, CancellationToken ct = default);

    Task<IReadOnlyList<PoliticaInstitucional>> ListarPoliticas(AmbitoPolitica? ambito = null, CancellationToken ct = default);

    Task<IReadOnlyList<VersionPoliticaInstitucional>> ListarVersiones(Guid politicaId, CancellationToken ct = default);
}
