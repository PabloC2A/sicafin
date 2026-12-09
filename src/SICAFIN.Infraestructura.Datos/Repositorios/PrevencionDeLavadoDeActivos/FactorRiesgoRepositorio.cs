using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavadoDeActivos;

/// <summary>Direct Dapper SQL for <c>pla_factor_riesgo</c> (<c>SCRUM-89</c>, <c>ADR-035</c>).</summary>
public sealed class FactorRiesgoRepositorio : IFactorRiesgoRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO pla_factor_riesgo (factor_id, dimension, descripcion, peso, metodologia_version)
        VALUES (@factorId, @dimension, @descripcion, @peso, @metodologiaVersion);
        """;

    public FactorRiesgoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, FactorRiesgo factor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(factor);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                factorId = factor.FactorId,
                dimension = factor.DimensionComoTexto(),
                descripcion = factor.Descripcion,
                peso = factor.Peso,
                metodologiaVersion = factor.MetodologiaVersion,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }
}
