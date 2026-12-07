using SICAFIN.Dominio.CalificacionYProvisiones;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="PoliticaProvision"/> (<c>cre_politica_provision</c>; <c>SCRUM-96</c>).</summary>
public interface IPoliticaProvisionRepositorio
{
    Task<PoliticaProvision?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid politicaProvisionId,
        CancellationToken ct = default);

    Task<PoliticaProvision?> ObtenerAbiertaPorMatriz(
        ITransaccionUnidadDeTrabajo tx,
        Guid matrizCalificacionId,
        CancellationToken ct = default);

    Task<IReadOnlyList<PoliticaProvision>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid? matrizCalificacionId,
        bool soloVigentes,
        DateOnly fechaReferencia,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        PoliticaProvision politica,
        CancellationToken ct = default);

    Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo tx,
        Guid politicaProvisionId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);
}
