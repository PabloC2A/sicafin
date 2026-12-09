using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Aplicacion.Puertos.PrevencionLavado;

/// <summary>Persistence port of the <see cref="SenalAlerta"/> aggregate.</summary>
public interface ISenalAlertaRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, SenalAlerta senal, CancellationToken ct = default);

    Task<bool> ExisteCodigo(ITransaccionUnidadDeTrabajo transaccion, string codigo, CancellationToken ct = default);
}
