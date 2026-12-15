using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>Datos del titular de un crédito consultado en ventanilla.</summary>
public sealed record SocioTitularCreditoDatos(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    string Identificacion,
    string NombreTitular,
    string EstadoSocio);

/// <summary>Definición de tipo de transacción consultada para cobro de cuota (<c>tes_tipo_transaccion</c>).</summary>
public sealed record TipoTransaccionPagoCreditoDatos(
    Guid TipoId,
    string Codigo,
    bool AfectaEfectivo,
    bool PermitidaNorma,
    bool RequiereDobleFirma,
    Dinero MontoDobleFirma);

/// <summary>Datos inmutables de intención financiera para doble firma de cobro de cuota (<c>aud_intencion_financiera</c>).</summary>
public sealed record IntencionFinancieraPagoCreditoEntrada(
    Guid IntencionFinancieraId,
    int Version,
    string TipoOperacion,
    Guid CreditoId,
    Guid CanalId,
    long MontoCentavos,
    Guid TurnoId,
    DateOnly FechaOperativa,
    Guid SolicitanteId,
    string PayloadCanonicoJson,
    string HuellaIntencion,
    DateTimeOffset CreadaEnUtc);

/// <summary>Datos de creación de solicitud pendiente de doble firma (<c>aud_solicitud_aprobacion</c>).</summary>
public sealed record SolicitudAprobacionPagoCreditoEntrada(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    DateTimeOffset FechaSolicitudUtc,
    Guid IntencionFinancieraId);

/// <summary>Contexto consolidado de solicitud de aprobación e intención financiera inmutable.</summary>
public sealed record SolicitudAprobacionPagoCreditoContexto(
    Guid SolicitudAprobacionId,
    string Operacion,
    string Tabla,
    string RegistroId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    Guid? IntencionFinancieraId,
    string? TipoOperacionIntencion,
    Guid? CreditoIdIntencion,
    Guid? CanalIdIntencion,
    long? MontoCentavosIntencion,
    Guid? TurnoIdIntencion,
    DateOnly? FechaOperativaIntencion,
    Guid? SolicitanteIdIntencion,
    string? HuellaIntencion,
    bool Consumida);

/// <summary>
/// Puerto de persistencia transaccional para cobro de cuotas de crédito en ventanilla
/// (<c>cre_pago_credito</c>, <c>cre_pago_detalle</c>, <c>cre_cargo_credito</c>,
/// <c>cre_cuota_credito</c>, <c>cre_credito</c>).
/// </summary>
public interface IPagoCreditoRepositorio
{
    /// <summary>Obtiene los datos del socio titular del crédito desde <c>per_socio</c> y <c>per_persona</c>.</summary>
    Task<SocioTitularCreditoDatos?> ObtenerTitularCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de segmento contable del producto en <c>cre_producto_credito</c>.</summary>
    Task<Guid?> ObtenerSegmentoProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el canal de pago por código normalizado desde <c>cre_canal_pago</c>.</summary>
    Task<CanalPago?> ObtenerCanalPagoPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Lista el orden de imputación configurado para <paramref name="productoId"/> y <paramref name="canalId"/>.</summary>
    Task<IReadOnlyList<OrdenImputacion>> ListarOrdenImputacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        Guid canalId,
        CancellationToken ct = default);

    /// <summary>Lista todos los cargos de mora registrados para las cuotas del crédito.</summary>
    Task<IReadOnlyList<CargoCredito>> ListarCargosPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el tipo de transacción por su código canónico en <c>tes_tipo_transaccion</c>.</summary>
    Task<TipoTransaccionPagoCreditoDatos?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Inserta nuevos cargos de mora generados sobre cuotas vencidas en <c>cre_cargo_credito</c>.</summary>
    Task InsertarCargos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CargoCredito> cargos,
        CancellationToken ct = default);

    /// <summary>Actualiza el monto pagado de los cargos de mora afectados en <c>cre_cargo_credito</c>.</summary>
    Task ActualizarCargosPagados(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CargoCredito> cargos,
        CancellationToken ct = default);

    /// <summary>Actualiza capital pagado, interés pagado y estado de las cuotas afectadas en <c>cre_cuota_credito</c>.</summary>
    Task ActualizarCuotasPagadas(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CuotaCredito> cuotas,
        CancellationToken ct = default);

    /// <summary>Actualiza saldos, días de mora y estado del crédito en <c>cre_credito</c>.</summary>
    Task ActualizarCreditoTrasPago(
        ITransaccionUnidadDeTrabajo transaccion,
        Dominio.Credito.Credito credito,
        CancellationToken ct = default);

    /// <summary>Inserta la cabecera en <c>cre_pago_credito</c> y sus renglones en <c>cre_pago_detalle</c>.</summary>
    Task InsertarPagoYDetalles(
        ITransaccionUnidadDeTrabajo transaccion,
        PagoCredito pago,
        CancellationToken ct = default);

    /// <summary>Persiste la intención inmutable y la solicitud de doble firma pendiente.</summary>
    Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraPagoCreditoEntrada intencion,
        SolicitudAprobacionPagoCreditoEntrada solicitud,
        CancellationToken ct = default);

    /// <summary>Obtiene una solicitud de aprobación con su intención financiera y estado de consumo.</summary>
    Task<SolicitudAprobacionPagoCreditoContexto?> ObtenerSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudAprobacionId,
        CancellationToken ct = default);

    /// <summary>Incrementa <c>tes_turno_caja.saldo_sistema</c> tras cobrar en efectivo.</summary>
    Task IncrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default);

    /// <summary>Libera bloqueos vigentes (<c>ENCAJE_CREDITO</c>/<c>GARANTE</c>) y garantías reales al cancelar el crédito.</summary>
    Task LiberarGarantiasYBloqueosPorCancelacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);
}
