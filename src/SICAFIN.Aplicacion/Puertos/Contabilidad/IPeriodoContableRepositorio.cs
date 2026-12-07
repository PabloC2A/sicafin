using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Puerto de persistencia para periodos contables mensuales (<c>con_periodo_contable</c>, <c>SCRUM-57</c>).</summary>
public interface IPeriodoContableRepositorio
{
    /// <summary>Obtiene un periodo contable por su identificador.</summary>
    Task<PeriodoContable?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default);

    /// <summary>Obtiene un periodo contable por ejercicio y mes (1 a 12).</summary>
    Task<PeriodoContable?> ObtenerPorEjercicioYMes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ejercicioId,
        int mes,
        CancellationToken ct = default);

    /// <summary>Lista todos los periodos contables de un ejercicio ordenados por mes (<c>SCRUM-114</c>).</summary>
    Task<IReadOnlyList<PeriodoContable>> ListarPorEjercicio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ejercicioId,
        CancellationToken ct = default);

    /// <summary>Cuenta los asientos en estado <c>BORRADOR</c> registrados en el periodo.</summary>
    Task<int> ContarAsientosEnBorrador(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo periodo contable abierto en <c>con_periodo_contable</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default);

    /// <summary>Persiste el cierre del periodo contable en <c>con_periodo_contable</c>.</summary>
    Task ActualizarCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default);
}
