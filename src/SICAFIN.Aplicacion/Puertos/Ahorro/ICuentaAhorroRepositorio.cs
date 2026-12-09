using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;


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
/// Resumen de titular, saldos, bloqueos vigentes y monto máximo retirable para confirmación previa al retiro
/// (<c>CU-D1.3</c>, <c>SCRUM-47</c>).
/// </summary>
public sealed record CuentaRetiroResumen(
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid SocioId,
    Guid PersonaId,
    string EstadoSocio,
    string IdentificacionTitular,
    string NombreTitular,
    string EstadoCuenta,
    Dinero SaldoContable,
    Dinero SaldoBloqueadoVigente,
    Dinero SaldoDisponibleVista,
    Dinero SaldoMinimoComponente,
    Dinero MontoMaximoRetirable);

/// <summary>Datos inmutables de la intención financiera de un retiro con doble firma (<c>aud_intencion_financiera</c>, <c>SCRUM-47</c>).</summary>
public sealed record IntencionFinancieraRetiroEntrada(
    Guid IntencionFinancieraId,
    int Version,
    string TipoOperacion,
    Guid? CuentaId,
    Guid? ComponenteId,
    long MontoCentavos,
    Guid? TurnoId,
    DateOnly FechaOperativa,
    Guid SolicitanteId,
    string PayloadCanonicoJson,
    string HuellaIntencion,
    DateTimeOffset CreadaEnUtc);

/// <summary>Datos de creación de una solicitud pendiente de doble firma (<c>aud_solicitud_aprobacion</c>, <c>SCRUM-47</c>).</summary>
public sealed record SolicitudAprobacionRetiroEntrada(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    DateTimeOffset FechaSolicitudUtc,
    Guid IntencionFinancieraId);

/// <summary>Contexto consolidado de una solicitud de aprobación y su intención inmutable (<c>SCRUM-47</c> CA-4, CA-5, CA-14).</summary>
public sealed record SolicitudAprobacionRetiroContexto(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    DateTimeOffset FechaSolicitudUtc,
    DateTimeOffset? FechaResolucionUtc,
    Guid? IntencionFinancieraId,
    string? TipoOperacionIntencion,
    Guid? CuentaIdIntencion,
    Guid? ComponenteIdIntencion,
    long? MontoCentavosIntencion,
    Guid? TurnoIdIntencion,
    DateOnly? FechaOperativaIntencion,
    Guid? SolicitanteIdIntencion,
    string? HuellaIntencion,
    bool Consumida);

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

    /// <summary>Consulta titular, saldos, bloqueos vigentes (<c>v_aho_saldo_disponible</c>) y <c>saldo_minimo</c> para confirmar un retiro (<c>CU-D1.3</c>).</summary>
    Task<CuentaRetiroResumen?> ObtenerResumenParaRetiro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? cuentaAhorroId,
        string? numeroCuenta,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Consulta la suma de bloqueos vigentes en <c>aho_bloqueo_ahorro</c> y el saldo disponible en <c>v_aho_saldo_disponible</c>.</summary>
    Task<(Dinero SaldoBloqueadoVigente, Dinero SaldoDisponibleVista)> ObtenerDisponibilidadRetiro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAhorroId,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador del tipo de transacción <c>RET_AHO</c> en <c>tes_tipo_transaccion</c>.</summary>
    Task<Guid?> ObtenerTipoTransaccionRetiroAhorroId(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de un tipo de transacción por su código en <c>tes_tipo_transaccion</c>.</summary>
    Task<Guid?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Obtiene la configuración de doble firma (<c>requiere_doble_firma</c>, <c>monto_doble_firma</c>) de un tipo de transacción.</summary>
    Task<(bool RequiereDobleFirma, Dinero MontoDobleFirma)?> ObtenerReglaDobleFirmaTipoTransaccion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default);

    /// <summary>Persiste la intención inmutable en <c>aud_intencion_financiera</c> y su solicitud pendiente en <c>aud_solicitud_aprobacion</c>.</summary>
    Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraRetiroEntrada intencion,
        SolicitudAprobacionRetiroEntrada solicitud,
        CancellationToken ct = default);

    /// <summary>Obtiene una solicitud de aprobación con su intención financiera inmutable y estado de consumo en <c>tes_transaccion</c>.</summary>
    Task<SolicitudAprobacionRetiroContexto?> ObtenerSolicitudAprobacionRetiro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudAprobacionId,
        CancellationToken ct = default);

    /// <summary>
    /// Registra un movimiento de retiro en <c>aho_movimiento_ahorro</c>, actualiza <c>aho_saldo_componente</c>
    /// y actualiza <c>aho_cuenta_ahorro</c> (incluyendo reactivación de cuenta <c>INACTIVA</c>) en la misma transacción (<c>SCRUM-47</c>).
    /// </summary>
    Task RegistrarRetiro(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAhorro cuenta,
        MovimientoAhorro movimiento,
        CancellationToken ct = default);

    /// <summary>Actualiza <c>tes_turno_caja.saldo_sistema</c> descontando el efectivo entregado en el retiro.</summary>
    Task DecrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default);
}
