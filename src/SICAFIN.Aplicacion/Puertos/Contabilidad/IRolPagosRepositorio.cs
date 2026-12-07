using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Nomina;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>
/// Puerto transaccional de persistencia del agregado <see cref="RolPagos"/> y sus insumos
/// (<c>con_rol_pagos</c>, <c>con_rol_pagos_detalle</c>, <c>con_concepto_nomina</c>; <c>SCRUM-127</c>, <c>ADR-035</c>).
/// </summary>
public interface IRolPagosRepositorio
{
    /// <summary>Obtiene el contexto del periodo contable indicado, o <c>null</c> si no existe.</summary>
    Task<PeriodoContableContexto?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa abierta actual en <c>reg_fecha_operativa</c>, o <c>null</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Lista los empleados con relación laboral vigente dentro del rango del periodo.</summary>
    Task<IReadOnlyList<Empleado>> ListarEmpleadosActivosEnPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaInicioPeriodo,
        DateOnly fechaFinPeriodo,
        CancellationToken ct = default);

    /// <summary>Lista los conceptos de nómina vigentes a la fecha de evaluación.</summary>
    Task<IReadOnlyList<ConceptoNominaVigente>> ListarConceptosNominaVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Verifica si ya existe un rol de pagos registrado para el periodo textual <c>AAAA-MM</c>.</summary>
    Task<bool> ExisteRolEnPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        string periodo,
        CancellationToken ct = default);

    /// <summary>Obtiene un rol de pagos con sus líneas de detalle, o <c>null</c> si no existe.</summary>
    Task<RolPagos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid rolPagosId,
        CancellationToken ct = default);

    /// <summary>Inserta la cabecera del rol en estado <c>BORRADOR</c> y todas sus líneas de detalle.</summary>
    Task InsertarBorradorYDetalles(
        ITransaccionUnidadDeTrabajo transaccion,
        RolPagos rol,
        CancellationToken ct = default);

    /// <summary>Actualiza el rol al estado <c>APROBADO</c> registrando el usuario aprobador.</summary>
    Task ActualizarAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        RolPagos rol,
        CancellationToken ct = default);

    /// <summary>Actualiza el rol al estado <c>PAGADO</c> vinculando su asiento contable y transacción.</summary>
    Task ActualizarPago(
        ITransaccionUnidadDeTrabajo transaccion,
        RolPagos rol,
        CancellationToken ct = default);
}
