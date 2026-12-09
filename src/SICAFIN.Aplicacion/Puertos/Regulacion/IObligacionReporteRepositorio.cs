using SICAFIN.Dominio.Reportes;

namespace SICAFIN.Aplicacion.Puertos.Regulacion;

/// <summary>Puerto de persistencia para <see cref="ObligacionReporte"/> (<c>rep_obligacion_reporte</c>).</summary>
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
