using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Gobierno;

/// <summary>
/// Puerto de persistencia transaccional para imposición y consulta de multas estatutarias a socios
/// (<c>per_cargo_socio</c>, <c>per_concepto_cargo</c>; <c>SCRUM-108 / CU-D4.4</c>, <c>ADR-035</c>).
/// </summary>
public interface IMultaSocioRepositorio
{
    /// <summary>Obtiene la fecha operativa en estado <c>ABIERTA</c> de <c>reg_fecha_operativa</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Obtiene el concepto de cargo por su identificador, conservando <c>Guid.Empty</c> si carece de resolución.</summary>
    Task<ConceptoCargo?> ObtenerConceptoCargoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid conceptoId,
        CancellationToken ct = default);

    /// <summary>Indica si ya existe un cargo no condonado para la combinación de sesión, socio y concepto.</summary>
    Task<bool> ExisteCargoEnSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        Guid socioId,
        Guid conceptoId,
        CancellationToken ct = default);

    /// <summary>Inserta de forma atómica los cargos generados al multar socios en una sesión.</summary>
    Task InsertarCargos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CargoSocio> cargos,
        CancellationToken ct = default);

    /// <summary>Lista los cargos registrados en <c>per_cargo_socio</c> asociados a una sesión.</summary>
    Task<IReadOnlyList<CargoSocio>> ListarCargosPorSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        CancellationToken ct = default);
}
