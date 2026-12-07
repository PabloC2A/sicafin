using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Puerto de persistencia para ejercicios contables anuales (<c>con_ejercicio</c>, <c>SCRUM-57</c>).</summary>
public interface IEjercicioRepositorio
{
    /// <summary>Obtiene un ejercicio contable por su identificador.</summary>
    Task<Ejercicio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ejercicioId,
        CancellationToken ct = default);

    /// <summary>Obtiene un ejercicio contable por año calendario.</summary>
    Task<Ejercicio?> ObtenerPorAnio(
        ITransaccionUnidadDeTrabajo transaccion,
        int anio,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo ejercicio contable en <c>con_ejercicio</c> (<c>SCRUM-114</c>).</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Ejercicio ejercicio,
        CancellationToken ct = default);

    /// <summary>Actualiza el cierre de un ejercicio contable en <c>con_ejercicio</c> (<c>SCRUM-114</c>).</summary>
    Task ActualizarCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        Ejercicio ejercicio,
        CancellationToken ct = default);
}
