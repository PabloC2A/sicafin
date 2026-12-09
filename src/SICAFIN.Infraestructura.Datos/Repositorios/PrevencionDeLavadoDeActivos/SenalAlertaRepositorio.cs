using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavadoDeActivos;

/// <summary>Direct Dapper SQL for <c>pla_senal_alerta</c> (<c>SCRUM-89</c>, <c>ADR-035</c>).</summary>
public sealed class SenalAlertaRepositorio : ISenalAlertaRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO pla_senal_alerta (senal_id, codigo, descripcion, tipologia)
        VALUES (@senalId, @codigo, @descripcion, @tipologia);
        """;

    private const string SqlExisteCodigo = """
        SELECT 1 FROM pla_senal_alerta WHERE codigo = @codigo COLLATE NOCASE LIMIT 1;
        """;

    public SenalAlertaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, SenalAlerta senal, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(senal);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                senalId = senal.SenalId,
                codigo = senal.Codigo,
                descripcion = senal.Descripcion,
                tipologia = senal.Tipologia,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public async Task<bool> ExisteCodigo(ITransaccionUnidadDeTrabajo transaccion, string codigo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(transaccion, SqlExisteCodigo, new { codigo }, ct)
            .ConfigureAwait(false);
        return existe.HasValue;
    }
}
