using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>
/// Repositorio SQL directo con Dapper para la tabla <c>tes_caja</c>
/// (<c>SCRUM-35</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CajaRepositorio : ICajaRepositorio
{
    private const string Columnas = """
        caja_id AS CajaId,
        oficina_id AS OficinaId,
        tipo AS Tipo,
        limite_efectivo AS LimiteEfectivo
        """;

    internal const string SqlObtenerPorId = $"""
        SELECT {Columnas}
        FROM tes_caja
        WHERE caja_id = @cajaId
        LIMIT 1;
        """;

    internal const string SqlListar = $"""
        SELECT {Columnas}
        FROM tes_caja
        WHERE (@oficinaId IS NULL OR oficina_id = @oficinaId)
        ORDER BY tipo ASC, caja_id ASC;
        """;

    internal const string SqlInsertar = """
        INSERT INTO tes_caja (
            caja_id, oficina_id, tipo, limite_efectivo
        ) VALUES (
            @cajaId, @oficinaId, @tipo, @limiteEfectivo
        );
        """;

    internal const string SqlActualizar = """
        UPDATE tes_caja
        SET oficina_id = @oficinaId,
            tipo = @tipo,
            limite_efectivo = @limiteEfectivo
        WHERE caja_id = @cajaId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public CajaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Caja?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cajaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCaja>(
            transaccion,
            SqlObtenerPorId,
            new { cajaId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Caja>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? oficinaId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCaja>(
            transaccion,
            SqlListar,
            new { oficinaId },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Caja caja,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(caja);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    cajaId = caja.CajaId,
                    oficinaId = caja.OficinaId,
                    tipo = caja.TipoComoTexto(),
                    limiteEfectivo = caja.LimiteEfectivo,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Caja caja,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(caja);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizar,
                new
                {
                    cajaId = caja.CajaId,
                    oficinaId = caja.OficinaId,
                    tipo = caja.TipoComoTexto(),
                    limiteEfectivo = caja.LimiteEfectivo,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static Caja Mapear(FilaCaja fila)
    {
        var tipo = Caja.ParsearTipo(fila.Tipo);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de caja persistido inválido: '{fila.Tipo}'.");
        }

        return Caja.Reconstruir(fila.CajaId, fila.OficinaId, tipo.Valor, fila.LimiteEfectivo);
    }

    private sealed record FilaCaja(
        Guid CajaId,
        Guid OficinaId,
        string Tipo,
        Dinero LimiteEfectivo);
}
