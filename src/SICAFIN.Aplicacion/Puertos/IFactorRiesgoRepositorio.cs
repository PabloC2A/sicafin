using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Aplicacion.Puertos.PrevencionLavado;

/// <summary>Persistence port of the <see cref="FactorRiesgo"/> aggregate.</summary>
public interface IFactorRiesgoRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, FactorRiesgo factor, CancellationToken ct = default);
}
