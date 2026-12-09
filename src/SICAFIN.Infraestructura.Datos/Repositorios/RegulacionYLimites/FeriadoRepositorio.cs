using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="Feriado"/> (<c>reg_feriado</c>;
/// <c>SCRUM-63</c>, <c>DEC-92</c>, <c>ADR-035</c>).
/// </summary>
public sealed class FeriadoRepositorio : IFeriadoRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT feriado_id AS FeriadoId,
               fecha AS Fecha,
               nombre AS Nombre,
               ambito AS Ambito,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta,
               norma_id AS NormaId
        FROM reg_feriado
        WHERE feriado_id = @feriadoId
        LIMIT 1;
        """;

    private const string SqlListarPorFechaYAmbito = """
        SELECT feriado_id AS FeriadoId,
               fecha AS Fecha,
               nombre AS Nombre,
               ambito AS Ambito,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta,
               norma_id AS NormaId
        FROM reg_feriado
        WHERE fecha = @fecha
          AND ambito = @ambito
        ORDER BY vigente_desde ASC;
        """;

    private const string SqlExisteNorma = """
        SELECT EXISTS (
            SELECT 1
            FROM reg_norma
            WHERE norma_id = @normaId
        );
        """;

    private const string SqlObtenerFechaOperativa = """
        SELECT fecha_negocio AS Fecha
        FROM reg_fecha_operativa
        WHERE estado IN ('ABIERTA', 'EN_CIERRE')
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_feriado (
            feriado_id, fecha, nombre, ambito, vigente_desde, vigente_hasta, norma_id
        ) VALUES (
            @feriadoId, @fecha, @nombre, @ambito, @vigenteDesde, @vigenteHasta, @normaId
        );
        """;

    private const string SqlCerrarVigencia = """
        UPDATE reg_feriado
        SET vigente_hasta = @vigenteHasta
        WHERE feriado_id = @feriadoId;
        """;

    private const string SqlListarFeriados = """
        SELECT feriado_id AS FeriadoId,
               fecha AS Fecha,
               nombre AS Nombre,
               ambito AS Ambito,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta,
               norma_id AS NormaId
        FROM reg_feriado
        WHERE (@anioPrefijo IS NULL OR fecha LIKE @anioPrefijo)
          AND (@soloVigentes = 0 OR (vigente_desde <= fecha AND (vigente_hasta IS NULL OR vigente_hasta >= fecha)))
        ORDER BY fecha ASC, ambito ASC, vigente_desde ASC;
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public FeriadoRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<Feriado?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid feriadoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaFeriado>(new CommandDefinition(
            SqlObtenerPorId,
            new { feriadoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Materializar(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Feriado>> ListarPorFechaYAmbito(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fecha,
        AmbitoFeriado ambito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<FilaFeriado>(new CommandDefinition(
            SqlListarPorFechaYAmbito,
            new
            {
                fecha,
                ambito = Feriado.AmbitoATexto(ambito),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Materializar)];
    }

    /// <inheritdoc />
    public async Task<bool> ExisteNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid normaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            SqlExisteNorma,
            new { normaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaFecha>(new CommandDefinition(
            SqlObtenerFechaOperativa,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila?.Fecha;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaLectura(CancellationToken ct = default)
    {
        var fila = await _consultas.ConsultarUno<FilaFecha>(SqlObtenerFechaOperativa, ct: ct).ConfigureAwait(false);
        return fila?.Fecha;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Feriado feriado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(feriado);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                feriadoId = feriado.FeriadoId,
                fecha = feriado.Fecha,
                nombre = feriado.Nombre,
                ambito = Feriado.AmbitoATexto(feriado.Ambito),
                vigenteDesde = feriado.VigenteDesde,
                vigenteHasta = feriado.VigenteHasta,
                normaId = feriado.NormaId,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid feriadoId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlCerrarVigencia,
            new { feriadoId, vigenteHasta },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Feriado>> ListarFeriados(
        int? anio = null,
        bool soloVigentes = true,
        CancellationToken ct = default)
    {
        var anioPrefijo = anio is { } valor ? $"{valor:0000}-%" : null;
        var filas = await _consultas.Consultar<FilaFeriado>(
            SqlListarFeriados,
            new
            {
                anioPrefijo,
                soloVigentes = soloVigentes ? 1 : 0,
            },
            ct).ConfigureAwait(false);

        return [.. filas.Select(Materializar)];
    }

    private static Feriado Materializar(FilaFeriado fila)
    {
        var ambito = Feriado.ParsearAmbito(fila.Ambito);
        if (ambito.EsFallo)
        {
            throw new InvalidOperationException(
                $"Registro de reg_feriado '{fila.FeriadoId:D}' contiene un ámbito no válido: '{fila.Ambito}'.");
        }

        return Feriado.Rehidratar(
            fila.FeriadoId,
            fila.Fecha,
            fila.Nombre,
            ambito.Valor,
            fila.VigenteDesde,
            fila.VigenteHasta,
            fila.NormaId);
    }

    private sealed class FilaFeriado
    {
        public Guid FeriadoId { get; init; }
        public DateOnly Fecha { get; init; }
        public string Nombre { get; init; } = string.Empty;
        public string Ambito { get; init; } = string.Empty;
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public Guid? NormaId { get; init; }
    }

    private sealed class FilaFecha
    {
        public DateOnly Fecha { get; init; }
    }
}
