using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>Acceso persistente al catálogo y estado vigente de capacidades institucionales (<c>cfg_capacidad*</c>).</summary>
public interface ICapacidadInstitucionalRepositorio
{
    /// <summary>Lista todas las capacidades registradas ordenadas por categoría y código.</summary>
    Task<IReadOnlyList<CapacidadInstitucional>> ListarTodas(CancellationToken ct = default);

    /// <summary>Obtiene una capacidad por su código canónico (insensible a mayúsculas).</summary>
    Task<CapacidadInstitucional?> ObtenerPorCodigo(string codigo, CancellationToken ct = default);

    /// <summary>Obtiene una capacidad dentro de una transacción abierta.</summary>
    Task<CapacidadInstitucional?> ObtenerPorCodigo(ITransaccionUnidadDeTrabajo tx, string codigo, CancellationToken ct = default);

    /// <summary>Persiste la nueva configuración de estado/modalidad de una capacidad institucional.</summary>
    Task Actualizar(ITransaccionUnidadDeTrabajo tx, CapacidadInstitucional capacidad, CancellationToken ct = default);
}
