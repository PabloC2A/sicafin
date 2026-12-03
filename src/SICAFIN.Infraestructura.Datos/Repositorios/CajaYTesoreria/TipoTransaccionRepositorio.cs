using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>
/// Repositorio SQL directo con Dapper para la tabla <c>tes_tipo_transaccion</c>
/// (<c>SCRUM-35</c>, <c>ADR-035</c>).
/// </summary>
public sealed class TipoTransaccionRepositorio : ITipoTransaccionRepositorio
{
    private const string Columnas = """
        tipo_id AS TipoId,
        codigo AS Codigo,
        modulo AS Modulo,
        naturaleza AS Naturaleza,
        afecta_efectivo AS AfectaEfectivoEntero,
        permitida_norma AS PermitidaNormaEntero,
        requiere_doble_firma AS RequiereDobleFirmaEntero,
        monto_doble_firma AS MontoDobleFirma
        """;

    internal const string SqlObtenerPorId = $"""
        SELECT {Columnas}
        FROM tes_tipo_transaccion
        WHERE tipo_id = @tipoId
        LIMIT 1;
        """;

    internal const string SqlObtenerPorCodigo = $"""
        SELECT {Columnas}
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    internal const string SqlListar = $"""
        SELECT {Columnas}
        FROM tes_tipo_transaccion
        WHERE (@soloPermitidosNorma = 0 OR permitida_norma = 1)
        ORDER BY modulo ASC, codigo ASC;
        """;

    internal const string SqlInsertar = """
        INSERT INTO tes_tipo_transaccion (
            tipo_id, codigo, modulo, naturaleza, afecta_efectivo,
            permitida_norma, requiere_doble_firma, monto_doble_firma
        ) VALUES (
            @tipoId, @codigo, @modulo, @naturaleza, @afectaEfectivo,
            @permitidaNorma, @requiereDobleFirma, @montoDobleFirma
        );
        """;

    internal const string SqlActualizar = """
        UPDATE tes_tipo_transaccion
        SET codigo = @codigo,
            modulo = @modulo,
            naturaleza = @naturaleza,
            afecta_efectivo = @afectaEfectivo,
            permitida_norma = @permitidaNorma,
            requiere_doble_firma = @requiereDobleFirma,
            monto_doble_firma = @montoDobleFirma
        WHERE tipo_id = @tipoId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public TipoTransaccionRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<TipoTransaccion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoTransaccion>(
            transaccion,
            SqlObtenerPorId,
            new { tipoId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<TipoTransaccion?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoTransaccion>(
            transaccion,
            SqlObtenerPorCodigo,
            new { codigo = codigo.Trim().ToUpperInvariant() },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TipoTransaccion>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        bool soloPermitidosNorma = false,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaTipoTransaccion>(
            transaccion,
            SqlListar,
            new { soloPermitidosNorma = soloPermitidosNorma ? 1L : 0L },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoTransaccion tipoTransaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(tipoTransaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                ParametrosPersistencia(tipoTransaccion),
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoTransaccion tipoTransaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(tipoTransaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizar,
                ParametrosPersistencia(tipoTransaccion),
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static object ParametrosPersistencia(TipoTransaccion tipo) => new
    {
        tipoId = tipo.TipoId,
        codigo = tipo.Codigo,
        modulo = tipo.ModuloComoTexto(),
        naturaleza = tipo.NaturalezaComoTexto(),
        afectaEfectivo = tipo.AfectaEfectivo ? 1L : 0L,
        permitidaNorma = tipo.PermitidaNorma ? 1L : 0L,
        requiereDobleFirma = tipo.RequiereDobleFirma ? 1L : 0L,
        montoDobleFirma = tipo.MontoDobleFirma,
    };

    private static TipoTransaccion Mapear(FilaTipoTransaccion fila)
    {
        var modulo = TipoTransaccion.ParsearModulo(fila.Modulo);
        if (modulo.EsFallo)
        {
            throw new InvalidOperationException($"Módulo de tipo de transacción persistido inválido: '{fila.Modulo}'.");
        }

        var naturaleza = TipoTransaccion.ParsearNaturaleza(fila.Naturaleza);
        if (naturaleza.EsFallo)
        {
            throw new InvalidOperationException($"Naturaleza de tipo de transacción persistida inválida: '{fila.Naturaleza}'.");
        }

        return TipoTransaccion.Reconstruir(
            fila.TipoId,
            fila.Codigo,
            modulo.Valor,
            naturaleza.Valor,
            fila.AfectaEfectivoEntero != 0,
            fila.PermitidaNormaEntero != 0,
            fila.RequiereDobleFirmaEntero != 0,
            fila.MontoDobleFirma);
    }

    private sealed record FilaTipoTransaccion(
        Guid TipoId,
        string Codigo,
        string Modulo,
        string Naturaleza,
        long AfectaEfectivoEntero,
        long PermitidaNormaEntero,
        long RequiereDobleFirmaEntero,
        Dinero MontoDobleFirma);
}
