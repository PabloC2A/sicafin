using SICAFIN.Dominio.RiesgoCrediticio;

namespace SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;

/// <summary>Proyección de lectura de un crédito vigente con sus garantías para el corte trimestral.</summary>
public sealed record CreditoParaCorteDatos(
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    Guid SegmentoId,
    string CodigoSegmento,
    string TipoOperacion,
    int DiasMora,
    string EstadoCartera,
    long SaldoCapitalCentavos,
    long CapitalVencidoCentavos,
    long InteresDevengadoCentavos,
    long InteresEnSuspensoCentavos,
    long CoberturaAutoliquidableCentavos,
    long CoberturaHipotecariaCentavos,
    long ProvisionPreviaCentavos);

/// <summary>Registro de persistencia de <c>cre_corte_credito</c>.</summary>
public sealed record CorteCreditoRegistro(
    Guid CreditoId,
    DateOnly FechaCorte,
    Guid PeriodoContableId,
    int DiasMora,
    string Categoria,
    Guid PoliticaProvisionId,
    long PorVencerCentavos,
    long NoDevengaCentavos,
    long VencidoCentavos,
    long SaldoTotalCentavos,
    long CuotaPeriodoCentavos,
    string TipoOperacion,
    long CoberturaAutoliquidableCentavos,
    long CoberturaHipotecariaCentavos,
    long BaseProvisionCentavos,
    long ProvisionRequeridaCentavos,
    long ProvisionConstituidaCentavos,
    long InteresDevengadoCentavos,
    long InteresEnSuspensoCentavos,
    Guid SegmentoId,
    string CodigoSegmento);

/// <summary>Registro de persistencia de <c>cre_calificacion_activo</c>.</summary>
public sealed record CalificacionActivoRegistro(
    Guid CalificacionActivoId,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    string TipoActivo,
    Guid CuentaContableId,
    Guid? InversionId,
    Guid? DacionId,
    string? Referencia,
    DateOnly? FechaExigibilidad,
    int DiasMora,
    string Categoria,
    Guid PoliticaProvisionId,
    bool Exento,
    string? Fundamento,
    long SaldoCentavos,
    long ProvisionRequeridaCentavos,
    long ProvisionConstituidaCentavos);

/// <summary>Datos del asiento de provisión aprobado consultado para validar cobertura del informe.</summary>
public sealed record AsientoProvisionResumen(
    Guid AsientoId,
    string Estado,
    string Tipo,
    long TotalDebeCentavos);

/// <summary>Datos consolidados de un crédito y su último corte para evaluar el castigo.</summary>
public sealed record CreditoParaCastigoDatos(
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    Guid SegmentoId,
    string CodigoSegmento,
    string Estado,
    string EstadoCartera,
    int DiasMora,
    long SaldoCapitalCentavos,
    long InteresDevengadoCentavos,
    string? CategoriaUltimoCorte,
    long? SaldoUltimoCorteCentavos,
    long? ProvisionConstituidaUltimoCorteCentavos,
    DateOnly? FechaUltimoCorte);

/// <summary>Registro de persistencia de <c>cre_castigo_credito</c>.</summary>
public sealed record CastigoCreditoRegistro(
    Guid CastigoId,
    Guid CreditoId,
    DateOnly Fecha,
    long CapitalCentavos,
    long InteresesCentavos,
    Guid ResolucionId,
    Guid AsientoId);

/// <summary>Datos consolidados de un crédito castigado y sus recuperaciones previas en cuentas de orden.</summary>
public sealed record CastigoParaRecuperacionDatos(
    Guid CastigoId,
    Guid CreditoId,
    string NumeroOperacion,
    Guid SocioId,
    string EstadoCredito,
    long CapitalCastigadoCentavos,
    long CapitalRecuperadoPrevioCentavos);

/// <summary>
/// Puerto de persistencia del módulo D7 Riesgo y provisiones
/// (<c>SCRUM-97</c>, <c>SCRUM-99</c>, <c>SCRUM-100</c>, <c>SCRUM-101</c>; <c>ADR-035</c>).
/// </summary>
public interface IRiesgoYProvisionesRepositorio
{
    Task<IReadOnlyList<BandaProvisionVigente>> ListarBandasVigentes(
        ITransaccionUnidadDeTrabajo tx,
        string? tipoActivo,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task<IReadOnlyList<CreditoParaCorteDatos>> ListarCreditosVigentesParaCorte(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task InsertarOActualizarCorteCredito(
        ITransaccionUnidadDeTrabajo tx,
        CorteCreditoRegistro corte,
        CancellationToken ct = default);

    Task<IReadOnlyList<CorteCreditoRegistro>> ListarCortesPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task InsertarCalificacionActivo(
        ITransaccionUnidadDeTrabajo tx,
        CalificacionActivoRegistro calificacion,
        CancellationToken ct = default);

    Task<IReadOnlyList<CalificacionActivoRegistro>> ListarCalificacionesActivoPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task InsertarInformeCalificacion(
        ITransaccionUnidadDeTrabajo tx,
        InformeCalificacion informe,
        CancellationToken ct = default);

    Task InsertarLineaInforme(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        LineaInformeCalificacion linea,
        CancellationToken ct = default);

    Task<InformeCalificacion?> ObtenerInformePorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        CancellationToken ct = default);

    Task<InformeCalificacion?> ObtenerInformePorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task ActualizarAsientoInforme(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        Guid asientoId,
        CancellationToken ct = default);

    Task AprobarInforme(
        ITransaccionUnidadDeTrabajo tx,
        InformeCalificacion informe,
        CancellationToken ct = default);

    Task PresentarInforme(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        DateOnly fechaPresentacion,
        CancellationToken ct = default);

    Task<string?> ObtenerTipoOrganoDeResolucion(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default);

    Task<AsientoProvisionResumen?> ObtenerAsientoProvision(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default);

    Task<Guid?> ObtenerCuentaContableMovimientoPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        DateOnly fecha,
        CancellationToken ct = default);

    Task<CreditoParaCastigoDatos?> ObtenerCreditoParaCastigo(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default);

    Task InsertarCastigoCredito(
        ITransaccionUnidadDeTrabajo tx,
        CastigoCreditoRegistro castigo,
        CancellationToken ct = default);

    Task MarcarCreditoCastigado(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        long interesRegularizadoCentavos,
        CancellationToken ct = default);

    Task ActualizarCorteCastigoSiExiste(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        DateOnly fechaUltimoCorte,
        long valorCastigadoCentavos,
        DateOnly fechaCastigo,
        CancellationToken ct = default);

    Task<bool> ExisteReglaMatrizContable(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        string componente,
        Guid? segmentoId,
        string estadoCartera,
        DateOnly fecha,
        CancellationToken ct = default);

    Task<(Guid CuentaDebeId, Guid CuentaHaberId)?> ObtenerCuentasProvisionDesdeMatriz(
        ITransaccionUnidadDeTrabajo tx,
        Guid segmentoId,
        DateOnly fechaCorte,
        bool esLiberacion,
        CancellationToken ct = default);

    Task<CastigoParaRecuperacionDatos?> ObtenerCastigoParaRecuperacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default);
}
