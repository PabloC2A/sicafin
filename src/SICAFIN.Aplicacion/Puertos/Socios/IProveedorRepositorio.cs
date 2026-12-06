using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Socios;

/// <summary>
/// Puerto de persistencia transaccional del agregado <see cref="Proveedor"/> (<c>per_proveedor</c>;
/// <c>SCRUM-109 / CU-D3.7</c>, <c>ADR-035</c>).
/// </summary>
public interface IProveedorRepositorio
{
    /// <summary>Obtiene un proveedor por su identificador único.</summary>
    Task<Proveedor?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid proveedorId,
        CancellationToken ct = default);

    /// <summary>Obtiene el registro de proveedor en estado <c>ACTIVO</c> de una persona, si existe.</summary>
    Task<Proveedor?> ObtenerActivoPorPersonaId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo registro de proveedor en <c>per_proveedor</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Proveedor proveedor,
        CancellationToken ct = default);

    /// <summary>Actualiza el estado vigente del proveedor en <c>per_proveedor</c>.</summary>
    Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Proveedor proveedor,
        CancellationToken ct = default);
}
