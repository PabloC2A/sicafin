using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.Puertos.TiposCompartidos;

/// <summary>
/// Puerto de persistencia para el catálogo de provincias (<c>reg_provincia</c>; <c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public interface IProvinciaRepositorio
{
    /// <summary>Obtiene una provincia por su código INEC o <c>null</c> si no existe.</summary>
    Task<Provincia?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        string provinciaId,
        CancellationToken ct = default);

    /// <summary>Lista todas las provincias registradas ordenadas por código.</summary>
    Task<IReadOnlyList<Provincia>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva provincia en <c>reg_provincia</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Provincia provincia,
        CancellationToken ct = default);

    /// <summary>Actualiza el nombre de una provincia existente en <c>reg_provincia</c>.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Provincia provincia,
        CancellationToken ct = default);
}
