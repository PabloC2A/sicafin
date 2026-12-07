using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.Puertos.TiposCompartidos;

/// <summary>
/// Puerto de persistencia para el catálogo de cantones (<c>reg_canton</c>; <c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public interface ICantonRepositorio
{
    /// <summary>Obtiene un cantón por su código INEC o <c>null</c> si no existe.</summary>
    Task<Canton?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        string cantonId,
        CancellationToken ct = default);

    /// <summary>Lista los cantones registrados, opcionalmente filtrados por provincia.</summary>
    Task<IReadOnlyList<Canton>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        string? provinciaId = null,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo cantón en <c>reg_canton</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Canton canton,
        CancellationToken ct = default);

    /// <summary>Actualiza los datos de un cantón existente en <c>reg_canton</c>.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Canton canton,
        CancellationToken ct = default);
}
