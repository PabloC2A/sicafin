using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>per_tipo_relacion</c> (<c>SCRUM-33</c>, <c>ADR-035</c>).
/// </summary>
public sealed class TipoRelacionRepositorio : ITipoRelacionRepositorio
{
    private const string SqlColumnas = """
        tipo_relacion_id AS TipoRelacionId,
        codigo AS Codigo,
        grado_maximo AS GradoMaximo
        """;

    private const string SqlObtenerPorId = $"""
        SELECT {SqlColumnas}
        FROM per_tipo_relacion
        WHERE tipo_relacion_id = @tipoRelacionId
        LIMIT 1;
        """;

    private const string SqlObtenerPorCodigo = $"""
        SELECT {SqlColumnas}
        FROM per_tipo_relacion
        WHERE UPPER(codigo) = @codigo
        LIMIT 1;
        """;

    private const string SqlListar = $"""
        SELECT {SqlColumnas}
        FROM per_tipo_relacion
        ORDER BY codigo ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO per_tipo_relacion (tipo_relacion_id, codigo, grado_maximo)
        VALUES (@tipoRelacionId, @codigo, @gradoMaximo);
        """;

    private const string SqlActualizar = """
        UPDATE per_tipo_relacion
        SET codigo = @codigo,
            grado_maximo = @gradoMaximo
        WHERE tipo_relacion_id = @tipoRelacionId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public TipoRelacionRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<TipoRelacion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoRelacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoRelacion>(
            transaccion,
            SqlObtenerPorId,
            new { tipoRelacionId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : TipoRelacion.Reconstruir(fila.TipoRelacionId, fila.Codigo, checked((int)fila.GradoMaximo));
    }

    /// <inheritdoc />
    public async Task<TipoRelacion?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoRelacion>(
            transaccion,
            SqlObtenerPorCodigo,
            new { codigo = codigo.Trim().ToUpperInvariant() },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : TipoRelacion.Reconstruir(fila.TipoRelacionId, fila.Codigo, checked((int)fila.GradoMaximo));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TipoRelacion>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaTipoRelacion>(
            transaccion,
            SqlListar,
            ct: ct).ConfigureAwait(false);

        return filas
            .Select(static f => TipoRelacion.Reconstruir(f.TipoRelacionId, f.Codigo, checked((int)f.GradoMaximo)))
            .ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoRelacion tipoRelacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(tipoRelacion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                tipoRelacionId = tipoRelacion.TipoRelacionId,
                codigo = tipoRelacion.Codigo,
                gradoMaximo = tipoRelacion.GradoMaximo,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoRelacion tipoRelacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(tipoRelacion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizar,
            new
            {
                tipoRelacionId = tipoRelacion.TipoRelacionId,
                codigo = tipoRelacion.Codigo,
                gradoMaximo = tipoRelacion.GradoMaximo,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private sealed record FilaTipoRelacion(Guid TipoRelacionId, string Codigo, long GradoMaximo);
}
