using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Socios;

/// <summary>
/// Puerto de persistencia transaccional del agregado <see cref="Empleado"/> (<c>per_empleado</c>;
/// <c>SCRUM-109 / CU-D3.7</c>, <c>ADR-035</c>).
/// </summary>
public interface IEmpleadoRepositorio
{
    /// <summary>Obtiene un empleado por su identificador único.</summary>
    Task<Empleado?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid empleadoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el registro de empleado activo (<c>fecha_salida IS NULL</c>) de una persona, si existe.</summary>
    Task<Empleado?> ObtenerActivoPorPersonaId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa abierta en <c>reg_fecha_operativa</c>, o <c>null</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo registro de empleado en <c>per_empleado</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Empleado empleado,
        CancellationToken ct = default);

    /// <summary>Actualiza la fecha de salida del empleado desvinculado en <c>per_empleado</c>.</summary>
    Task ActualizarDesvinculacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Empleado empleado,
        CancellationToken ct = default);
}
