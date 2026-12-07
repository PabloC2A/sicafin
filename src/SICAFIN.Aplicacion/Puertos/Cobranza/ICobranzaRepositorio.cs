using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CreditoYCobranza;

namespace SICAFIN.Aplicacion.Puertos.Cobranza;

/// <summary>Proyección de un crédito en mora consultado para gestión de cobranza (<c>SCRUM-94 / CU-D6.1</c>).</summary>
public sealed record CreditoEnMoraDatos(
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    string NumeroSocio,
    string NombreSocio,
    long SaldoCapitalCentavos,
    long CapitalVencidoCentavos,
    int DiasMora,
    int CuotasVencidas,
    string EstadoCartera,
    DateOnly FechaVencimientoMasAntigua);

/// <summary>
/// Puerto de persistencia transaccional para cobranza, diferimiento extraordinario y precancelación
/// (<c>cre_gestion_cobranza</c>, <c>cre_credito_alivio</c>, <c>cre_cancelacion_anticipada</c>,
/// <c>cre_cuota_credito</c>, <c>cre_credito</c>, <c>aho_bloqueo_ahorro</c>;
/// <c>SCRUM-94</c>, <c>SCRUM-95</c>, <c>ADR-035</c>).
/// </summary>
public interface ICobranzaRepositorio
{
    /// <summary>Lista créditos vigentes con cuotas vencidas a <paramref name="fechaCorte"/> ordenados por mayor mora.</summary>
    Task<IReadOnlyList<CreditoEnMoraDatos>> ListarCreditosEnMora(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Lista el historial de gestiones de cobranza registradas para un crédito.</summary>
    Task<IReadOnlyList<GestionCobranza>> ListarGestionesPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Inserta una gestión de cobranza inmutable en <c>cre_gestion_cobranza</c>.</summary>
    Task InsertarGestion(
        ITransaccionUnidadDeTrabajo transaccion,
        GestionCobranza gestion,
        CancellationToken ct = default);

    /// <summary>Indica si el socio deudor ya registra un alivio/diferimiento en <c>cre_credito_alivio</c>.</summary>
    Task<bool> DeudorTieneDiferimientoRegistrado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Indica si existe una resolución en <c>gob_resolucion_organo</c>.</summary>
    Task<bool> ExisteResolucionOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Indica si existe un archivo digital de respaldo en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>Inserta la aplicación de medida de alivio/diferimiento en <c>cre_credito_alivio</c>.</summary>
    Task InsertarCreditoAlivio(
        ITransaccionUnidadDeTrabajo transaccion,
        AlivioDiferimientoCredito alivio,
        CancellationToken ct = default);

    /// <summary>Traslada los vencimientos de las cuotas diferidas en <c>cre_cuota_credito</c> y actualiza <c>cre_credito.fecha_vencimiento</c>.</summary>
    Task TrasladarVencimientoCuotas(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        IReadOnlyList<CuotaDiferida> cuotasDiferidas,
        DateOnly nuevaFechaVencimiento,
        CancellationToken ct = default);

    /// <summary>Inserta el registro de cancelación anticipada en <c>cre_cancelacion_anticipada</c>.</summary>
    Task InsertarCancelacionAnticipada(
        ITransaccionUnidadDeTrabajo transaccion,
        CancelacionAnticipada cancelacion,
        CancellationToken ct = default);

    /// <summary>Actualiza capital, interés, pagos y estado de las cuotas recalculadas en <c>cre_cuota_credito</c>.</summary>
    Task ActualizarCuotasRecalculadas(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CuotaRecalculadaPrecancelacion> cuotas,
        CancellationToken ct = default);

    /// <summary>Actualiza saldos, fecha de vencimiento, días de mora, estado de cartera y estado del crédito tras precancelar.</summary>
    Task ActualizarCreditoTrasPrecancelacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        long saldoCapitalCentavos,
        long capitalVencidoCentavos,
        long interesDevengadoCentavos,
        int diasMora,
        string estadoCartera,
        string estado,
        DateOnly fechaVencimiento,
        CancellationToken ct = default);

    /// <summary>Lista todos los bloqueos vigentes de ahorro asociados a un crédito (<c>GARANTE</c> y <c>ENCAJE_CREDITO</c>).</summary>
    Task<IReadOnlyList<BloqueoAhorro>> ListarBloqueosCreditoVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);
}
