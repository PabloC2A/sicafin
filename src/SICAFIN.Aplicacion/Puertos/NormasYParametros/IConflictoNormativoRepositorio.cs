using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="ConflictoNormativo"/> (<c>reg_conflicto_normativo</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>).</summary>
public interface IConflictoNormativoRepositorio
{
    Task<IReadOnlyList<ConflictoNormativo>> ListarPorNorma(
        ITransaccionUnidadDeTrabajo tx,
        Guid? normaId,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ConflictoNormativo conflicto,
        CancellationToken ct = default);
}
