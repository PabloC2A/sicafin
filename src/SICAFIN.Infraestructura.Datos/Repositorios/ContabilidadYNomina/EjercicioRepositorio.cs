using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>Repositorio Dapper sobre <c>con_ejercicio</c> (<c>SCRUM-57</c>).</summary>
public sealed class EjercicioRepositorio : IEjercicioRepositorio
{
    /// <inheritdoc />
    public async Task<Ejercicio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ejercicioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT ejercicio_id AS EjercicioId,
                   anio AS Anio,
                   estado AS Estado
            FROM con_ejercicio
            WHERE ejercicio_id = @ejercicioId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaEjercicio>(
            new CommandDefinition(sql, new { ejercicioId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<Ejercicio?> ObtenerPorAnio(
        ITransaccionUnidadDeTrabajo transaccion,
        int anio,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT ejercicio_id AS EjercicioId,
                   anio AS Anio,
                   estado AS Estado
            FROM con_ejercicio
            WHERE anio = @anio
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaEjercicio>(
            new CommandDefinition(sql, new { anio }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return Mapear(fila);
    }

    private static Ejercicio? Mapear(FilaEjercicio? fila)
    {
        if (fila is null)
        {
            return null;
        }

        var resultado = Ejercicio.Rehidratar(fila.EjercicioId, fila.Anio, fila.Estado);
        return resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException(resultado.Error.Mensaje);
    }

    private sealed class FilaEjercicio
    {
        public Guid EjercicioId { get; init; }
        public int Anio { get; init; }
        public string Estado { get; init; } = string.Empty;
    }
}
