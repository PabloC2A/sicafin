using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.Puertos.Ahorro;

/// <summary>
/// Puerto de persistencia transaccional para bloqueos y retenciones judiciales o UAFE sobre cuentas de ahorro
/// (<c>aho_bloqueo_ahorro</c>, <c>aho_cuenta_ahorro</c>, <c>v_aho_saldo_disponible</c>; <c>SCRUM-144 / CU-D3.8</c>, <c>ADR-035</c>).
/// </summary>
public interface IBloqueoAhorroRepositorio
{
    /// <summary>Obtiene un bloqueo de ahorro por su identificador, o <c>null</c> si no existe.</summary>
    Task<BloqueoAhorro?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid bloqueoId,
        CancellationToken ct = default);

    /// <summary>Lista todos los bloqueos registrados sobre una cuenta de ahorro ordenados cronológicamente.</summary>
    Task<IReadOnlyList<BloqueoAhorro>> ListarPorCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Lista los bloqueos en estado <c>VIGENTE</c> sobre una cuenta de ahorro.</summary>
    Task<IReadOnlyList<BloqueoAhorro>> ListarVigentesPorCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Consulta la suma de bloqueos vigentes y el saldo disponible en <c>v_aho_saldo_disponible</c>.</summary>
    Task<(Dinero SaldoBloqueadoVigente, Dinero SaldoDisponibleVista)> ObtenerDisponibilidadCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Resuelve el identificador de un tipo de transacción en <c>tes_tipo_transaccion</c> por código exacto.</summary>
    Task<Guid?> ObtenerTipoTransaccionIdPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Lista los feriados vigentes en <c>reg_feriado</c> dentro del rango de fechas indicado.</summary>
    Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    /// <summary>Indica si existe una política de retención documental en <c>aud_politica_retencion</c>.</summary>
    Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo bloqueo judicial o <c>RETENCION_PLA</c> en <c>aho_bloqueo_ahorro</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CancellationToken ct = default);

    /// <summary>Actualiza monto, ratificación o levantamiento de un bloqueo en <c>aho_bloqueo_ahorro</c>.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CancellationToken ct = default);

    /// <summary>Actualiza <c>estado</c> y <c>saldo_bloqueado</c> en <c>aho_cuenta_ahorro</c>.</summary>
    Task ActualizarEstadoYSaldoBloqueadoCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        CancellationToken ct = default);

    /// <summary>
    /// Persiste la liberación del bloqueo judicial/UAFE, el movimiento de débito por traslado en
    /// <c>aho_movimiento_ahorro</c>, el saldo por componente en <c>aho_saldo_componente</c> y la
    /// actualización de <c>aho_cuenta_ahorro</c> en la misma transacción (<c>CA-9</c>).
    /// </summary>
    Task RegistrarTrasladoFondos(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        CancellationToken ct = default);
}
