using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para la única oficina operativa de la caja
/// (<c>reg_oficina</c>; SCRUM-34, ADR-035).
/// </summary>
public sealed class OficinaRepositorio : IOficinaRepositorio
{
    private const string SqlColumnas = """
        oficina_id AS OficinaId,
        institucion_id AS InstitucionId,
        parroquia_id AS ParroquiaId,
        codigo_seps AS CodigoSeps,
        direccion AS Direccion,
        referencia AS Referencia,
        exhibe_autorizacion AS ExhibeAutorizacionEntero
        """;

    private const string SqlObtenerPorInstitucion = $"""
        SELECT {SqlColumnas}
        FROM reg_oficina
        WHERE institucion_id = @institucionId
        LIMIT 1;
        """;

    private const string SqlObtenerPorId = $"""
        SELECT {SqlColumnas}
        FROM reg_oficina
        WHERE oficina_id = @oficinaId
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_oficina (
            oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, referencia, exhibe_autorizacion
        ) VALUES (
            @oficinaId, @institucionId, @parroquiaId, @codigoSeps, @direccion, @referencia, @exhibeAutorizacion
        );
        """;

    private const string SqlActualizar = """
        UPDATE reg_oficina
        SET parroquia_id = @parroquiaId,
            direccion = @direccion,
            referencia = @referencia,
            exhibe_autorizacion = @exhibeAutorizacion
        WHERE oficina_id = @oficinaId;
        """;

    private const string SqlExisteParroquia = """
        SELECT 1
        FROM reg_parroquia
        WHERE parroquia_id = @parroquiaId
        LIMIT 1;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public OficinaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task<Oficina?> ObtenerPorInstitucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid institucionId,
        CancellationToken ct = default) =>
        ConsultarUnaAsync(transaccion, SqlObtenerPorInstitucion, new { institucionId }, ct);

    /// <inheritdoc />
    public Task<Oficina?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid oficinaId,
        CancellationToken ct = default) =>
        ConsultarUnaAsync(transaccion, SqlObtenerPorId, new { oficinaId }, ct);

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Oficina oficina,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(oficina);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    oficinaId = oficina.OficinaId,
                    institucionId = oficina.InstitucionId,
                    parroquiaId = oficina.ParroquiaId,
                    codigoSeps = oficina.CodigoSeps,
                    direccion = oficina.Direccion,
                    referencia = oficina.Referencia,
                    exhibeAutorizacion = oficina.ExhibeAutorizacion ? 1L : 0L,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Oficina oficina,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(oficina);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizar,
                new
                {
                    oficinaId = oficina.OficinaId,
                    parroquiaId = oficina.ParroquiaId,
                    direccion = oficina.Direccion,
                    referencia = oficina.Referencia,
                    exhibeAutorizacion = oficina.ExhibeAutorizacion ? 1L : 0L,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> ParroquiaExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var encontrado = await ConsultaSql.ConsultarEscalarEnTransaccion<long?>(
            transaccion,
            SqlExisteParroquia,
            new { parroquiaId },
            ct).ConfigureAwait(false);

        return encontrado is not null;
    }

    private static async Task<Oficina?> ConsultarUnaAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        string sql,
        object parametros,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOficina>(
            transaccion,
            sql,
            parametros,
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : Oficina.Reconstruir(
                fila.OficinaId,
                fila.InstitucionId,
                fila.ParroquiaId,
                fila.CodigoSeps,
                fila.Direccion,
                fila.Referencia,
                fila.ExhibeAutorizacionEntero != 0);
    }

    private sealed record FilaOficina(
        Guid OficinaId,
        Guid InstitucionId,
        string ParroquiaId,
        string CodigoSeps,
        string Direccion,
        string? Referencia,
        long ExhibeAutorizacionEntero);
}
