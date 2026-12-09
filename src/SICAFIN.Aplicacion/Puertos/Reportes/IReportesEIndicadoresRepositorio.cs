using SICAFIN.Dominio.Reportes;

namespace SICAFIN.Aplicacion.Puertos.Reportes;

/// <summary>Información resumida de un período contable y su ejercicio fiscal.</summary>
public sealed record PeriodoContableInfo(
    Guid PeriodoContableId,
    Guid EjercicioId,
    int Anio,
    int Mes,
    DateOnly FechaCorte,
    string Estado,
    DateTimeOffset? FechaValidacionB11Utc);

/// <summary>Saldo de una cuenta contable al cierre de un período.</summary>
public sealed record SaldoCuentaCierreInfo(
    Guid CuentaContableId,
    string Codigo,
    string Nombre,
    string Grupo,
    string Naturaleza,
    bool Movimiento,
    long SaldoCentavos);

/// <summary>Movimiento de flujo de efectivo por actividad para un período (<c>v_con_flujo_efectivo</c>).</summary>
public sealed record FlujoEfectivoCuentaInfo(
    Guid CuentaContableId,
    string Codigo,
    string Nombre,
    string Actividad,
    long SaldoInicialCentavos,
    long SaldoFinalCentavos,
    long VariacionCentavos);

/// <summary>Totales de ecuación contable al corte de un período.</summary>
public sealed record TotalesEcuacionBalanceInfo(
    long ActivoCentavos,
    long PasivoCentavos,
    long PatrimonioCentavos,
    long ResultadoEjercicioCentavos);

/// <summary>Información de obligación regulatoria asociada a una estructura.</summary>
public sealed record ObligacionEstructuraInfo(
    Guid ObligacionId,
    string Codigo,
    string Periodicidad,
    int? DiaLimite,
    DateOnly FechaLimiteCalculada);

/// <summary>
/// Puerto de persistencia y consultas regulatorias del módulo D10 Reportes e indicadores
/// (<c>SCRUM-78</c>, <c>SCRUM-92</c>, <c>SCRUM-93</c>).
/// </summary>
public interface IReportesEIndicadoresRepositorio
{
    // --- Período contable y saldos ---

    Task<PeriodoContableInfo?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default);

    Task<PeriodoContableInfo?> ObtenerPeriodoPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task ActualizarEstadoPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        string nuevoEstado,
        DateTimeOffset? fechaValidacionB11Utc,
        CancellationToken ct = default);

    Task<IReadOnlyList<SaldoCuentaCierreInfo>> ObtenerSaldosCierrePeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default);

    Task<IReadOnlyList<FlujoEfectivoCuentaInfo>> ObtenerFlujoEfectivoPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default);

    Task<TotalesEcuacionBalanceInfo> ObtenerTotalesBalancePeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default);

    Task<long> ObtenerSaldoContableCuentaEnPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        Guid cuentaContableId,
        CancellationToken ct = default);

    // --- Firmantes (E-REP-003) ---

    Task<Guid?> ObtenerPersonaIdDeUsuario(
        ITransaccionUnidadDeTrabajo tx,
        Guid usuarioId,
        CancellationToken ct = default);

    Task<Guid?> ObtenerPersonaIdDeDignatario(
        ITransaccionUnidadDeTrabajo tx,
        Guid dignatarioId,
        CancellationToken ct = default);

    // --- Estructuras, campos y reglas de cuadre (SCRUM-78) ---

    Task<EstructuraReporte?> ObtenerEstructuraPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        CancellationToken ct = default);

    Task<EstructuraReporte?> ObtenerEstructuraVigentePorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task<IReadOnlyList<EstructuraReporte>> ListarEstructuras(
        ITransaccionUnidadDeTrabajo tx,
        string? codigoFiltro = null,
        bool soloVigentes = false,
        DateOnly? fechaReferencia = null,
        CancellationToken ct = default);

    Task InsertarEstructura(
        ITransaccionUnidadDeTrabajo tx,
        EstructuraReporte estructura,
        CancellationToken ct = default);

    Task CerrarVigenciaEstructura(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);

    Task InsertarCampoEstructura(
        ITransaccionUnidadDeTrabajo tx,
        CampoEstructura campo,
        CancellationToken ct = default);

    Task<IReadOnlyList<CampoEstructura>> ListarCamposEstructura(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        CancellationToken ct = default);

    Task InsertarReglaCuadre(
        ITransaccionUnidadDeTrabajo tx,
        ReglaCuadre regla,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReglaCuadre>> ListarReglasCuadre(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        CancellationToken ct = default);

    Task<ObligacionEstructuraInfo?> ObtenerObligacionParaEstructura(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        PeriodoContableInfo periodo,
        CancellationToken ct = default);

    Task<long> CalcularValorOperativoParaRegla(
        ITransaccionUnidadDeTrabajo tx,
        string codigoEstructura,
        ReglaCuadre regla,
        Guid periodoContableId,
        CancellationToken ct = default);

    Task<int> ContarEstructurasObligatoriasSinAceptar(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    // --- Reportes emitidos y líneas (SCRUM-93, SCRUM-92) ---

    Task<ReporteEmitido?> ObtenerReporteEmitidoPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReporteEmitido>> ListarReportesEmitidos(
        ITransaccionUnidadDeTrabajo tx,
        Guid? periodoContableId = null,
        string? tipo = null,
        CancellationToken ct = default);

    Task<bool> ExisteEstructuraAceptadaEnCorte(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task InsertarReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        ReporteEmitido reporte,
        CancellationToken ct = default);

    Task InsertarLineaReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        LineaReporteEmitido linea,
        CancellationToken ct = default);

    Task<IReadOnlyList<LineaReporteEmitido>> ListarLineasReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default);

    Task ActualizarEstadoValidado(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default);

    Task ActualizarFirmaReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        Guid firmadoContador,
        Guid firmadoRepresentante,
        CancellationToken ct = default);

    Task ActualizarEnvioReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        DateTimeOffset enviadoUtc,
        CancellationToken ct = default);

    Task ActualizarAcuseReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        string estadoFinal,
        string acuseRecibo,
        Guid? acuseArchivoId,
        CancellationToken ct = default);

    Task<Guid?> ObtenerCuentaResultadoEjercicioId(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);
}
