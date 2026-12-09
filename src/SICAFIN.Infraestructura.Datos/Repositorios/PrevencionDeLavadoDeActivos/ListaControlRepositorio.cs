using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavadoDeActivos;

/// <summary>Direct Dapper SQL for <c>pla_lista_control</c> (<c>SCRUM-89</c>, <c>ADR-035</c>).</summary>
public sealed class ListaControlRepositorio : IListaControlRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO pla_lista_control (lista_id, fuente, fecha_version)
        VALUES (@listaId, @fuente, @fechaVersion);
        """;

    public ListaControlRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, ListaControl lista, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(lista);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                listaId = lista.ListaId,
                fuente = lista.Fuente,
                fechaVersion = lista.FechaVersion,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }
}
