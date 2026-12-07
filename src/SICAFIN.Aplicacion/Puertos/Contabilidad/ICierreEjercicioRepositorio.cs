using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Cuentas patrimoniales del plan único requeridas para el cierre de ejercicio (<c>330105</c>/<c>3304</c>, <c>3603</c>, <c>3601</c>).</summary>
public sealed record CuentasPatrimonialesCierre(
    Guid CuentaReservaLegalId,
    Guid CuentaUtilidadEjercicioId,
    Guid CuentaUtilidadesAcumuladasId);

/// <summary>Resumen acumulado de las cuentas de resultados (<c>4</c> y <c>5</c>) del ejercicio diferenciando socios y terceros.</summary>
public sealed record ResumenResultadosEjercicio(
    IReadOnlyList<SaldoCuentaResultado> Cuentas,
    Dinero ExcedenteSocios,
    Dinero UtilidadTerceros);

/// <summary>
/// Puerto de persistencia para el agregado <see cref="CierreEjercicio"/> y sus detalles
/// (<c>con_cierre_ejercicio</c>, <c>con_reserva_legal</c>, <c>con_distribucion_excedente</c>,
/// <c>con_excedente_socio</c>; <c>SCRUM-114</c>).
/// </summary>
public interface ICierreEjercicioRepositorio
{
    /// <summary>Obtiene el cierre registrado para un ejercicio, si existe.</summary>
    Task<CierreEjercicio?> ObtenerPorEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default);

    /// <summary>Cuenta asientos en estado <c>BORRADOR</c> pertenecientes a cualquier periodo del ejercicio.</summary>
    Task<int> ContarBorradoresEnEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default);

    /// <summary>Calcula los saldos netos de cuentas 4 y 5 del ejercicio separando operaciones con socios y terceros.</summary>
    Task<ResumenResultadosEjercicio> CalcularResultadosEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default);

    /// <summary>Obtiene las cuentas patrimoniales de movimiento vigentes para reserva legal y resultados.</summary>
    Task<CuentasPatrimonialesCierre?> ObtenerCuentasPatrimonialesCierre(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCierre,
        CancellationToken ct = default);

    /// <summary>Calcula la base de reparto de cada socio activo según <paramref name="baseReparto"/>.</summary>
    Task<IReadOnlyList<BaseSocioExcedente>> CalcularBasesSocios(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        int anio,
        BaseRepartoExcedente baseReparto,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la resolución de asamblea en <c>gob_resolucion_organo</c>.</summary>
    Task<bool> ResolucionAsambleaExiste(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe el informe/auditoría del órgano de control en <c>aud_auditoria</c>.</summary>
    Task<bool> AuditoriaControlExiste(
        ITransaccionUnidadDeTrabajo tx,
        Guid auditoriaId,
        CancellationToken ct = default);

    /// <summary>Inserta el cierre del ejercicio junto con su reserva legal y distribución entre socios.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        CierreEjercicio cierre,
        CancellationToken ct = default);
}
