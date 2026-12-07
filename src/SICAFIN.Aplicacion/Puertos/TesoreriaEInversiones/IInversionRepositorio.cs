using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.TesoreriaEInversiones;

namespace SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="Inversion"/>
/// (<c>tes_inversion</c>; <c>SCRUM-122</c>, <c>ADR-035</c>).
/// </summary>
public interface IInversionRepositorio
{
    /// <summary>Obtiene una inversión registrada por su identificador.</summary>
    Task<Inversion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid inversionId,
        CancellationToken ct = default);

    /// <summary>Lista las inversiones asociadas a una entidad financiera autorizada.</summary>
    Task<IReadOnlyList<Inversion>> ListarPorEntidad(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid entidadSfnId,
        CancellationToken ct = default);

    /// <summary>Obtiene la suma en centavos de las inversiones vigentes, global o por entidad financiera.</summary>
    Task<Dinero> ObtenerTotalInversionesVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? entidadSfnId = null,
        CancellationToken ct = default);

    /// <summary>Verifica si la cuenta contable existe en <c>con_plan_cuenta</c> y acepta movimientos.</summary>
    Task<bool> ExisteCuentaContableMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la resolución vigente emitida por el órgano directivo (<c>gob_resolucion_organo</c>).</summary>
    Task<bool> ExisteResolucionDirectivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva inversión en <c>tes_inversion</c> dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Inversion inversion,
        CancellationToken ct = default);

    /// <summary>Actualiza estado, devengo, retención o asiento de una inversión existente.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Inversion inversion,
        CancellationToken ct = default);
}
