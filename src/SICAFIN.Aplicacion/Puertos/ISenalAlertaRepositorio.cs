using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavadoDeActivos;

/// <summary>Persistence port of the <see cref="SenalAlerta"/> aggregate (<c>SCRUM-89</c>, <c>ADR-035</c>).</summary>
public interface ISenalAlertaRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, SenalAlerta senal, CancellationToken ct = default);

    Task<bool> ExisteCodigo(ITransaccionUnidadDeTrabajo transaccion, string codigo, CancellationToken ct = default);
}
