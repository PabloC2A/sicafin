using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para <see cref="VersionRequisitoCargo"/> (<c>reg_requisito_cargo</c>;
/// <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public interface IRequisitoCargoRepositorio
{
    /// <summary>Verifica la existencia del grupo de caja en <c>reg_grupo_caja</c>.</summary>
    Task<bool> ExisteGrupo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid grupoId,
        CancellationToken ct = default);

    /// <summary>Lista todas las versiones existentes para la combinación de grupo, cargo y requisito.</summary>
    Task<IReadOnlyList<VersionRequisitoCargo>> ListarPorGrupoCargoYRequisito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid grupoId,
        CargoRequisito cargo,
        TipoRequisitoCargo requisito,
        CancellationToken ct = default);

    /// <summary>Cierra la vigencia de una versión abierta actualizando únicamente <c>vigente_hasta</c>.</summary>
    Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva versión de requisito de cargo.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        VersionRequisitoCargo requisito,
        CancellationToken ct = default);

    /// <summary>Lista requisitos de cargo en solo lectura.</summary>
    Task<IReadOnlyList<VersionRequisitoCargo>> ListarRequisitos(
        Guid? grupoId = null,
        CancellationToken ct = default);
}
