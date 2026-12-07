using SICAFIN.Dominio.OriginacionDeCredito;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para los niveles de aprobación del manual de crédito
/// (<c>cre_nivel_aprobacion</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>, <c>ADR-035</c>).
/// </summary>
public interface INivelAprobacionRepositorio
{
    /// <summary>Lista los niveles de aprobación registrados para una versión de manual.</summary>
    Task<IReadOnlyList<NivelAprobacion>> ListarPorVersion(
        ITransaccionUnidadDeTrabajo tx,
        Guid versionManualId,
        CancellationToken ct = default);

    /// <summary>Inserta un lote de niveles de aprobación en <c>cre_nivel_aprobacion</c>.</summary>
    Task InsertarLote(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<NivelAprobacion> niveles,
        CancellationToken ct = default);
}
