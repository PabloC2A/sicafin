using SICAFIN.Dominio.ReportesEIndicadores;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="ObligacionReporte"/> (<c>rep_obligacion_reporte</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>).</summary>
public interface IObligacionReporteRepositorio
{
    Task<IReadOnlyList<ObligacionReporte>> ListarPorNorma(
        ITransaccionUnidadDeTrabajo tx,
        Guid? normaId,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ObligacionReporte obligacion,
        CancellationToken ct = default);
}
