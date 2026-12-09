using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Tesoreria;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TesoreriaEInversiones;

/// <summary>
/// Repositorio Dapper de <see cref="EntidadSfn"/> sobre <c>tes_entidad_sfn</c>
/// (<c>SCRUM-98</c>, <c>ADR-035</c>).
/// </summary>
public sealed class EntidadSfnRepositorio : IEntidadSfnRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public EntidadSfnRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (SELECT 1 FROM per_persona WHERE persona_id = @personaId);
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { personaId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) != 0L;
    }

    /// <inheritdoc />
    public async Task<EntidadSfn?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid entidadSfnId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT entidad_sfn_id AS EntidadSfnId,
                   persona_id AS PersonaId,
                   tipo AS Tipo,
                   codigo_entidad AS CodigoEntidad
            FROM tes_entidad_sfn
            WHERE entidad_sfn_id = @entidadSfnId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaEntidadSfn>(
            new CommandDefinition(sql, new { entidadSfnId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : EntidadSfn.Reconstruir(fila.EntidadSfnId, fila.PersonaId, fila.Tipo, fila.CodigoEntidad);
    }

    /// <inheritdoc />
    public async Task<EntidadSfn?> ObtenerPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT entidad_sfn_id AS EntidadSfnId,
                   persona_id AS PersonaId,
                   tipo AS Tipo,
                   codigo_entidad AS CodigoEntidad
            FROM tes_entidad_sfn
            WHERE persona_id = @personaId
            ORDER BY entidad_sfn_id ASC
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaEntidadSfn>(
            new CommandDefinition(sql, new { personaId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : EntidadSfn.Reconstruir(fila.EntidadSfnId, fila.PersonaId, fila.Tipo, fila.CodigoEntidad);
    }

    /// <inheritdoc />
    public async Task<EntidadSfn?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigoEntidad,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT entidad_sfn_id AS EntidadSfnId,
                   persona_id AS PersonaId,
                   tipo AS Tipo,
                   codigo_entidad AS CodigoEntidad
            FROM tes_entidad_sfn
            WHERE codigo_entidad = @codigoEntidad
            ORDER BY entidad_sfn_id ASC
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaEntidadSfn>(
            new CommandDefinition(sql, new { codigoEntidad }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : EntidadSfn.Reconstruir(fila.EntidadSfnId, fila.PersonaId, fila.Tipo, fila.CodigoEntidad);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        EntidadSfn entidad,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(entidad);

        const string sql = """
            INSERT INTO tes_entidad_sfn (
                entidad_sfn_id, persona_id, tipo, codigo_entidad
            ) VALUES (
                @entidadSfnId, @personaId, @tipo, @codigoEntidad
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    entidadSfnId = entidad.EntidadSfnId,
                    personaId = entidad.PersonaId,
                    tipo = entidad.Tipo,
                    codigoEntidad = entidad.CodigoEntidad,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        EntidadSfn entidad,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(entidad);

        const string sql = """
            UPDATE tes_entidad_sfn
            SET tipo = @tipo,
                codigo_entidad = @codigoEntidad
            WHERE entidad_sfn_id = @entidadSfnId;
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    entidadSfnId = entidad.EntidadSfnId,
                    tipo = entidad.Tipo,
                    codigoEntidad = entidad.CodigoEntidad,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaEntidadSfn
    {
        public Guid EntidadSfnId { get; init; }
        public Guid PersonaId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string CodigoEntidad { get; init; } = string.Empty;
    }
}
