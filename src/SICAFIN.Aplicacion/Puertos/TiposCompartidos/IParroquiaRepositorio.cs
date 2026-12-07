using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.Puertos.TiposCompartidos;

/// <summary>
/// Puerto de persistencia para el catálogo de parroquias (<c>reg_parroquia</c>; <c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public interface IParroquiaRepositorio
{
    /// <summary>Obtiene una parroquia por su código INEC o <c>null</c> si no existe.</summary>
    Task<Parroquia?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default);

    /// <summary>Lista las parroquias registradas, opcionalmente filtradas por cantón.</summary>
    Task<IReadOnlyList<Parroquia>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        string? cantonId = null,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva parroquia en <c>reg_parroquia</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Parroquia parroquia,
        CancellationToken ct = default);

    /// <summary>Actualiza los datos de una parroquia existente en <c>reg_parroquia</c>.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Parroquia parroquia,
        CancellationToken ct = default);
}
