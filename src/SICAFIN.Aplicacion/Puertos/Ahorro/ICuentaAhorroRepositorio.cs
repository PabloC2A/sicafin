using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Aplicacion.Puertos.Ahorro;

/// <summary>
/// Contexto del producto de ahorro a la vista activo y su componente operativo vigente
/// (<c>cmp_producto_financiero</c>, <c>aho_componente_ahorro</c>; <c>SCRUM-42</c>).
/// </summary>
public sealed record ProductoAhorroVigenteContexto(
    ProductoFinanciero Producto,
    ComponenteAhorro Componente);

/// <summary>
/// Contexto de un turno de caja en estado <c>ABIERTO</c> para registrar el depósito inicial
/// (<c>tes_turno_caja</c>; <c>CU-D1.2</c>, <c>SCRUM-42</c>).
/// </summary>
public sealed record TurnoCajaAbiertoContexto(
    Guid TurnoId,
    Guid CajaId,
    Guid CajeroId,
    DateOnly Fecha);

/// <summary>
/// Contexto agregado de captaciones para evaluar límites prudenciales sobre depósitos iniciales
/// (<c>PCT_AHO_SOCIO</c> y régimen de arranque <c>LIM5_*</c>; <c>DEC-72</c>).
/// </summary>
public sealed record ContextoCaptacionesCaja(
    int SociosConSaldo,
    Dinero TotalDepositos);

/// <summary>
/// Resumen de titular y saldos de una cuenta de ahorro para confirmación previa al depósito
/// (<c>CU-D1.2</c>, <c>SCRUM-46</c>).
/// </summary>
public sealed record CuentaDepositoResumen(
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid SocioId,
    Guid PersonaId,
    string EstadoSocio,
    string IdentificacionTitular,
    string NombreTitular,
    string EstadoCuenta,
    Dinero SaldoContable,
    Dinero SaldoBloqueado,
    Dinero SaldoDisponible);

/// <summary>
/// Puerto de persistencia transaccional del agregado <see cref="CuentaAhorro"/> y consultas
/// operativas asociadas para <c>CU-D3.4 Abrir cuenta de ahorro</c> (<c>aho_cuenta_ahorro</c>,
/// <c>aho_saldo_componente</c>, <c>aho_movimiento_ahorro</c>; <c>SCRUM-42</c>, <c>ADR-035</c>).
/// </summary>
public interface ICuentaAhorroRepositorio
{
    /// <summary>Obtiene una cuenta de ahorro por su identificador junto con sus saldos por componente.</summary>
    Task<CuentaAhorro?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Obtiene la cuenta de ahorro única del socio indicado, o <c>null</c> si aún no tiene cuenta.</summary>
    Task<CuentaAhorro?> ObtenerPorSocioId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene el producto de ahorro a la vista <c>ACTIVO</c> y vigente en <paramref name="fechaOperativa"/>
    /// junto con su componente operativo activo, o <c>null</c> si no hay ninguno configurado.
    /// </summary>
    Task<ProductoAhorroVigenteContexto?> ObtenerProductoAhorroVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>
    /// Calcula el siguiente correlativo libre dentro de <c>BEGIN IMMEDIATE</c> a partir de
    /// <c>COALESCE(MAX(rowid), 0) + 1</c> avanzando si el número <c>AHO-{n:D6}</c> ya existe.
    /// </summary>
    Task<long> CalcularSiguienteCorrelativo(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador del tipo de transacción <c>DEP_AHO</c> en <c>tes_tipo_transaccion</c>.</summary>
    Task<Guid?> ObtenerTipoTransaccionDepositoAhorroId(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Consulta un turno de caja en estado <c>ABIERTO</c> en <c>tes_turno_caja</c>.</summary>
    Task<TurnoCajaAbiertoContexto?> ObtenerTurnoAbierto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        CancellationToken ct = default);

    /// <summary>Consulta el conteo de socios con saldo y el total de captaciones vigentes en cuentas no canceladas.</summary>
    Task<ContextoCaptacionesCaja> ObtenerContextoCaptaciones(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Consulta los acumulados de efectivo de una persona para controlar <c>EFECTIVO_MAXIMO</c> y <c>UMBRAL_LICITUD</c>.</summary>
    Task<(Dinero AcumuladoVentana, Dinero AcumuladoMes)> ObtenerAcumuladosEfectivoPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        DateOnly fechaOperativa,
        int diasVentana,
        CancellationToken ct = default);

    /// <summary>
    /// Persiste la nueva cuenta de ahorro, sus movimientos iniciales (si existen) antes del saldo por
    /// componente para satisfacer <c>trg_aho_saldo_componente__protegido_ins</c> y sus saldos por componente.
    /// </summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        CancellationToken ct = default);

    /// <summary>Obtiene una cuenta de ahorro por su número correlativo único junto con sus saldos por componente.</summary>
    Task<CuentaAhorro?> ObtenerPorNumeroCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        string numeroCuenta,
        CancellationToken ct = default);

    /// <summary>Consulta el resumen de titular y saldos de una cuenta por identificador o número para confirmar un depósito (<c>CU-D1.2</c>).</summary>
    Task<CuentaDepositoResumen?> ObtenerResumenParaDeposito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? cuentaAhorroId,
        string? numeroCuenta,
        CancellationToken ct = default);

    /// <summary>
    /// Registra un movimiento de depósito en <c>aho_movimiento_ahorro</c>, actualiza o crea
    /// <c>aho_saldo_componente</c> respaldado por el movimiento y actualiza <c>aho_cuenta_ahorro</c>
    /// (incluyendo reactivación de cuenta <c>INACTIVA</c>) en la misma transacción (<c>SCRUM-46</c>).
    /// </summary>
    Task RegistrarDeposito(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        CancellationToken ct = default);

    /// <summary>Actualiza <c>tes_turno_caja.saldo_sistema</c> sumando el efectivo recibido en el depósito inicial.</summary>
    Task IncrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default);
}
