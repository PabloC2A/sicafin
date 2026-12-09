using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Territorio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>reg_provincia</c> (<c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ProvinciaRepositorio : IProvinciaRepositorio
{
    private const string SqlColumnas = """
        provincia_id AS ProvinciaId,
        nombre AS Nombre
        """;

    private const string SqlObtenerPorId = $"""
        SELECT {SqlColumnas}
        FROM reg_provincia
        WHERE provincia_id = @provinciaId
        LIMIT 1;
        """;

    private const string SqlListar = $"""
        SELECT {SqlColumnas}
        FROM reg_provincia
        ORDER BY provincia_id ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_provincia (provincia_id, nombre)
        VALUES (@provinciaId, @nombre);
        """;

    private const string SqlActualizar = """
        UPDATE reg_provincia
        SET nombre = @nombre
        WHERE provincia_id = @provinciaId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ProvinciaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Provincia?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        string provinciaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(provinciaId);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaProvincia>(
            transaccion,
            SqlObtenerPorId,
            new { provinciaId = provinciaId.Trim() },
            ct).ConfigureAwait(false);

        return fila is null ? null : Provincia.Reconstruir(fila.ProvinciaId, fila.Nombre);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Provincia>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaProvincia>(
            transaccion,
            SqlListar,
            ct: ct).ConfigureAwait(false);

        return filas.Select(static f => Provincia.Reconstruir(f.ProvinciaId, f.Nombre)).ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Provincia provincia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(provincia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                provinciaId = provincia.ProvinciaId,
                nombre = provincia.Nombre,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Provincia provincia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(provincia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizar,
            new
            {
                provinciaId = provincia.ProvinciaId,
                nombre = provincia.Nombre,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private sealed record FilaProvincia(string ProvinciaId, string Nombre);
}
