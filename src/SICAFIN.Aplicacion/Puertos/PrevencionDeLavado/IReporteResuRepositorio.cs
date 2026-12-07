using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>Información del período contable y su fecha de corte para generar RESU (<c>con_periodo_contable</c>).</summary>
public sealed record PeriodoContableResuInfo(
    Guid PeriodoContableId,
    int Anio,
    int Mes,
    string Estado,
    DateOnly FechaCorte)
{
    public bool EstaCerrado => !string.Equals(Estado, "ABIERTO", StringComparison.Ordinal);
}

/// <summary>Identificadores de catálogo normativo vigentes para RESU y NO RESU (<c>rep_estructura_reporte</c>, <c>rep_obligacion_reporte</c>).</summary>
public sealed record CatalogoResuInfo(
    Guid EstructuraResuId,
    Guid ObligacionResuId,
    Guid ObligacionNoResuId);

/// <summary>
/// Puerto de persistencia para la generación de RESU / constancia NO RESU y registro de su envío manual
/// en <c>rep_reporte_emitido</c> y <c>rep_reporte_emitido_linea</c> (<c>CU-D11.4</c>, <c>SCRUM-79</c>, <c>ADR-035</c>).
/// </summary>
public interface IReporteResuRepositorio
{
    Task<PeriodoContableResuInfo?> ObtenerPeriodoContable(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default);

    Task<CatalogoResuInfo?> ObtenerCatalogoResu(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    Task<IReadOnlyList<OperacionResuCandidata>> ListarOperacionesVentana(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaDesdeExclusiva,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    Task<IReadOnlySet<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    Task<ReporteResu?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default);

    Task<ReporteResu?> ObtenerVigentePorPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        Guid estructuraResuId,
        CancellationToken ct = default);

    Task<IReadOnlyList<ReporteResu>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraResuId,
        string? estado = null,
        int limite = 200,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReporteResu reporte,
        CancellationToken ct = default);

    Task ActualizarEstadoValidado(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default);

    Task<bool> RegistrarEnvio(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        DateTimeOffset enviadoUtc,
        CancellationToken ct = default);

    Task<bool> RegistrarAcuse(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        string estadoFinal,
        string acuseRecibo,
        Guid? acuseArchivoId,
        CancellationToken ct = default);
}
