using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavadoDeActivos;

/// <summary>Persistence port of the <see cref="ListaControl"/> aggregate (<c>SCRUM-89</c>, <c>ADR-035</c>).</summary>
public interface IListaControlRepositorio
{
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, ListaControl lista, CancellationToken ct = default);
}
