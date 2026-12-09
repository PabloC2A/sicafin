using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Territorio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>reg_parroquia</c> (<c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ParroquiaRepositorio : IParroquiaRepositorio
{
    private const string SqlColumnas = """
        parroquia_id AS ParroquiaId,
        canton_id AS CantonId,
        nombre AS Nombre,
        tipo AS Tipo
        """;

    private const string SqlObtenerPorId = $"""
        SELECT {SqlColumnas}
        FROM reg_parroquia
        WHERE parroquia_id = @parroquiaId
        LIMIT 1;
        """;

    private const string SqlListar = $"""
        SELECT {SqlColumnas}
        FROM reg_parroquia
        WHERE (@cantonId IS NULL OR canton_id = @cantonId)
        ORDER BY parroquia_id ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo)
        VALUES (@parroquiaId, @cantonId, @nombre, @tipo);
        """;

    private const string SqlActualizar = """
        UPDATE reg_parroquia
        SET canton_id = @cantonId,
            nombre = @nombre,
            tipo = @tipo
        WHERE parroquia_id = @parroquiaId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ParroquiaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Parroquia?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(parroquiaId);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaParroquia>(
            transaccion,
            SqlObtenerPorId,
            new { parroquiaId = parroquiaId.Trim() },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Parroquia>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        string? cantonId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filtroCanton = string.IsNullOrWhiteSpace(cantonId) ? null : cantonId.Trim();
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaParroquia>(
            transaccion,
            SqlListar,
            new { cantonId = filtroCanton },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Parroquia parroquia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(parroquia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                parroquiaId = parroquia.ParroquiaId,
                cantonId = parroquia.CantonId,
                nombre = parroquia.Nombre,
                tipo = parroquia.TipoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Parroquia parroquia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(parroquia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizar,
            new
            {
                parroquiaId = parroquia.ParroquiaId,
                cantonId = parroquia.CantonId,
                nombre = parroquia.Nombre,
                tipo = parroquia.TipoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private static Parroquia Mapear(FilaParroquia fila)
    {
        var tipo = Parroquia.ParsearTipo(fila.Tipo);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de parroquia inválido en base de datos: '{fila.Tipo}'.");
        }

        return Parroquia.Reconstruir(fila.ParroquiaId, fila.CantonId, fila.Nombre, tipo.Valor);
    }

    private sealed record FilaParroquia(string ParroquiaId, string CantonId, string Nombre, string Tipo);
}
