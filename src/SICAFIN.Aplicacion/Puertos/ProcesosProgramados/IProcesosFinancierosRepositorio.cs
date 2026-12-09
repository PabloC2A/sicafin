namespace SICAFIN.Aplicacion.Puertos.ProcesosProgramados;

/// <summary>Cuenta de ahorro activa con tasa vigente para devengamiento diario (<c>SCRUM-59</c>).</summary>
public sealed record CuentaActivaParaDevengo(
    Guid CuentaAhorroId,
    Guid SocioId,
    long SaldoContableCentavos,
    long TasaNominalAnualMillonesimas);

/// <summary>Registro diario de interés a persistir en <c>aho_interes_ahorro_diario</c> (<c>SCRUM-59</c>).</summary>
public sealed record DevengoDiarioEntrada(
    Guid DevengoId,
    Guid CuentaAhorroId,
    DateOnly Fecha,
    long SaldoBaseCentavos,
    long TasaMillonesimas,
    int BaseDias,
    long InteresMillonesimasCentavo);

/// <summary>Cuenta con devengamientos diarios pendientes de capitalizar en un período (<c>SCRUM-60</c>).</summary>
public sealed record CuentaPendienteCapitalizacion(
    Guid CuentaAhorroId,
    Guid SocioId,
    long SaldoContableCentavos,
    Guid ComponenteAhorroId,
    long SaldoComponenteCentavos,
    int UltimaSecuenciaMovimiento,
    IReadOnlyList<long> DevengosMillonesimasCentavo,
    Guid? ProductoId = null);

/// <summary>Cuota de crédito candidata a vencimiento o generación de mora (<c>SCRUM-75</c>).</summary>
public sealed record CuotaParaMora(
    Guid CuotaId,
    Guid CreditoId,
    Guid SocioId,
    int Numero,
    DateOnly Vencimiento,
    long CapitalCentavos,
    long InteresCentavos,
    long CapitalPagadoCentavos,
    long InteresPagadoCentavos,
    string EstadoCuota,
    long TasaNominalAnualMillonesimas,
    long MoraYaRegistradaCentavos,
    long MoraPagadaCentavos,
    long MoraCondonadaCentavos,
    Guid? CargoMoraExistenteId,
    Guid? ProductoId = null,
    Guid? SegmentoId = null,
    string? EstadoCartera = null);

/// <summary>Cuenta de ahorro del socio disponible para débito automático (<c>SCRUM-75</c>).</summary>
public sealed record CuentaAhorroParaDebito(
    Guid CuentaAhorroId,
    Guid SocioId,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    Guid ComponenteId,
    long SaldoComponenteCentavos,
    int UltimaSecuenciaMovimiento,
    long SaldoMinimoCentavos = 0L);

/// <summary>Puerto de persistencia SQLite/Dapper para los procesos financieros <c>D15.1</c>, <c>D15.2</c> y <c>D15.3</c>.</summary>
public interface IProcesosFinancierosRepositorio
{
    Task<IReadOnlyList<CuentaActivaParaDevengo>> ListarCuentasActivasConTasaVigente(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    Task<bool> ExisteDevengoDiario(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        DateOnly fecha,
        CancellationToken ct = default);

    Task InsertarDevengoDiario(
        ITransaccionUnidadDeTrabajo tx,
        DevengoDiarioEntrada entrada,
        CancellationToken ct = default);

    Task ActualizarInteresAcumuladoCuenta(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        long interesAcumuladoCentavos,
        CancellationToken ct = default);

    Task<IReadOnlyList<CuentaPendienteCapitalizacion>> ListarCuentasConDevengosPendientes(
        ITransaccionUnidadDeTrabajo tx,
        string periodo,
        CancellationToken ct = default);

    Task<bool> ExisteCapitalizacionPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        string periodo,
        CancellationToken ct = default);

    Task RegistrarCapitalizacionYMovimiento(
        ITransaccionUnidadDeTrabajo tx,
        Guid capitalizacionId,
        Guid cuentaAhorroId,
        Guid componenteId,
        Guid transaccionId,
        Guid movimientoId,
        string periodo,
        DateOnly fechaValor,
        long interesCentavos,
        long saldoComponenteResultante,
        int nuevaSecuencia,
        CancellationToken ct = default);

    Task<IReadOnlyList<CuotaParaMora>> ListarCuotasVencidasParaMora(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task MarcarCuotaVencidaYRegistrarMora(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuotaId,
        Guid? cargoMoraExistenteId,
        long baseCapitalVencidoCentavos,
        long moraAcumuladaCentavos,
        CancellationToken ct = default);

    Task ActualizarEstadoMoraCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task<CuentaAhorroParaDebito?> ObtenerCuentaAhorroParaDebito(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        CancellationToken ct = default);

    Task<Guid?> ObtenerCanalDebitoCuentaId(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    Task RegistrarDebitoAutomaticoCuota(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        Guid cuotaId,
        Guid? cargoMoraId,
        Guid cuentaAhorroId,
        Guid componenteId,
        Guid transaccionId,
        Guid movimientoId,
        Guid pagoId,
        Guid canalId,
        DateOnly fechaCorte,
        long montoTotalCentavos,
        long abonoMoraCentavos,
        long abonoInteresCentavos,
        long abonoCapitalCentavos,
        long saldoComponenteResultante,
        int nuevaSecuencia,
        bool cuotaQuedaPagada,
        CancellationToken ct = default);
}
