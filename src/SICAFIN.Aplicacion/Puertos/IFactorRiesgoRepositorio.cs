using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavadoDeActivos;

/// <summary>Persistence port of the <see cref="FactorRiesgo"/> aggregate (<c>SCRUM-89</c>, <c>ADR-035</c>).</summary>
public interface IFactorRiesgoRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, FactorRiesgo factor, CancellationToken ct = default);
}
