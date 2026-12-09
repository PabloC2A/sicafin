using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Territorio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>reg_canton</c> (<c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CantonRepositorio : ICantonRepositorio
{
    private const string SqlColumnas = """
        canton_id AS CantonId,
        provincia_id AS ProvinciaId,
        nombre AS Nombre
        """;

    private const string SqlObtenerPorId = $"""
        SELECT {SqlColumnas}
        FROM reg_canton
        WHERE canton_id = @cantonId
        LIMIT 1;
        """;

    private const string SqlListar = $"""
        SELECT {SqlColumnas}
        FROM reg_canton
        WHERE (@provinciaId IS NULL OR provincia_id = @provinciaId)
        ORDER BY canton_id ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_canton (canton_id, provincia_id, nombre)
        VALUES (@cantonId, @provinciaId, @nombre);
        """;

    private const string SqlActualizar = """
        UPDATE reg_canton
        SET provincia_id = @provinciaId,
            nombre = @nombre
        WHERE canton_id = @cantonId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public CantonRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Canton?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        string cantonId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(cantonId);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCanton>(
            transaccion,
            SqlObtenerPorId,
            new { cantonId = cantonId.Trim() },
            ct).ConfigureAwait(false);

        return fila is null ? null : Canton.Reconstruir(fila.CantonId, fila.ProvinciaId, fila.Nombre);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Canton>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        string? provinciaId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filtroProvincia = string.IsNullOrWhiteSpace(provinciaId) ? null : provinciaId.Trim();
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCanton>(
            transaccion,
            SqlListar,
            new { provinciaId = filtroProvincia },
            ct).ConfigureAwait(false);

        return filas.Select(static f => Canton.Reconstruir(f.CantonId, f.ProvinciaId, f.Nombre)).ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Canton canton,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(canton);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                cantonId = canton.CantonId,
                provinciaId = canton.ProvinciaId,
                nombre = canton.Nombre,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Canton canton,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(canton);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizar,
            new
            {
                cantonId = canton.CantonId,
                provinciaId = canton.ProvinciaId,
                nombre = canton.Nombre,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private sealed record FilaCanton(string CantonId, string ProvinciaId, string Nombre);
}
