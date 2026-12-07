using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;

/// <summary>
/// Puerto de persistencia para el catálogo de tipos de relación entre personas
/// (<c>per_tipo_relacion</c>; <c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public interface ITipoRelacionRepositorio
{
    /// <summary>Obtiene un tipo de relación por identificador UUID o <c>null</c> si no existe.</summary>
    Task<TipoRelacion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoRelacionId,
        CancellationToken ct = default);

    /// <summary>Obtiene un tipo de relación por código normalizado o <c>null</c> si no existe.</summary>
    Task<TipoRelacion?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Lista todos los tipos de relación registrados ordenados por código.</summary>
    Task<IReadOnlyList<TipoRelacion>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo tipo de relación en <c>per_tipo_relacion</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoRelacion tipoRelacion,
        CancellationToken ct = default);

    /// <summary>Actualiza un tipo de relación existente en <c>per_tipo_relacion</c>.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoRelacion tipoRelacion,
        CancellationToken ct = default);
}
