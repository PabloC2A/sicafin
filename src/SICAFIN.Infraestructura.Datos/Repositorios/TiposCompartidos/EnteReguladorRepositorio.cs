using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Catalogos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>reg_ente_regulador</c>
/// (SCRUM-36, ADR-035).
/// </summary>
public sealed class EnteReguladorRepositorio : IEnteReguladorRepositorio
{
    private const string SqlColumnas = """
        ente_id AS EnteId,
        codigo AS Codigo,
        nombre AS Nombre
        """;

    private const string SqlObtenerPorCodigo = $"""
        SELECT {SqlColumnas}
        FROM reg_ente_regulador
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlListar = $"""
        SELECT {SqlColumnas}
        FROM reg_ente_regulador
        ORDER BY codigo ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_ente_regulador (ente_id, codigo, nombre)
        VALUES (@enteId, @codigo, @nombre);
        """;

    /// <summary>Inicializa el repositorio registrando manejadores SQLite.</summary>
    public EnteReguladorRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<EnteRegulador?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaEnteRegulador>(
            transaccion,
            SqlObtenerPorCodigo,
            new { codigo },
            ct).ConfigureAwait(false);

        return fila is null ? null : EnteRegulador.Reconstruir(fila.EnteId, fila.Codigo, fila.Nombre);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EnteRegulador>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaEnteRegulador>(
            transaccion,
            SqlListar,
            ct: ct).ConfigureAwait(false);

        return filas
            .Select(f => EnteRegulador.Reconstruir(f.EnteId, f.Codigo, f.Nombre))
            .ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        EnteRegulador ente,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(ente);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    enteId = ente.EnteId,
                    codigo = ente.Codigo,
                    nombre = ente.Nombre,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed record FilaEnteRegulador(Guid EnteId, string Codigo, string Nombre);
}
