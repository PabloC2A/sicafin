using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="SegmentoCredito"/>
/// (<c>cre_segmento_credito</c>) y <see cref="TasaMaxima"/> (<c>cre_tasa_maxima</c>;
/// <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public sealed class SegmentoCreditoRepositorio : ISegmentoCreditoRepositorio
{
    private const string SqlSegmentoConTasasPorId = """
        SELECT s.segmento_id AS SegmentoId,
               s.codigo AS Codigo,
               s.nombre AS Nombre,
               t.tasa_maxima_id AS TasaMaximaId,
               t.norma_id AS NormaId,
               t.tasa_efectiva_maxima AS TasaEfectivaMaxima,
               t.vigente_desde AS VigenteDesde,
               t.vigente_hasta AS VigenteHasta,
               t.registrado_en AS RegistradoEn
        FROM cre_segmento_credito s
        LEFT JOIN cre_tasa_maxima t ON t.segmento_id = s.segmento_id
        WHERE s.segmento_id = @segmentoId
        ORDER BY t.vigente_desde ASC, t.registrado_en ASC;
        """;

    private const string SqlSegmentoConTasasPorCodigo = """
        SELECT s.segmento_id AS SegmentoId,
               s.codigo AS Codigo,
               s.nombre AS Nombre,
               t.tasa_maxima_id AS TasaMaximaId,
               t.norma_id AS NormaId,
               t.tasa_efectiva_maxima AS TasaEfectivaMaxima,
               t.vigente_desde AS VigenteDesde,
               t.vigente_hasta AS VigenteHasta,
               t.registrado_en AS RegistradoEn
        FROM cre_segmento_credito s
        LEFT JOIN cre_tasa_maxima t ON t.segmento_id = s.segmento_id
        WHERE UPPER(TRIM(s.codigo)) = UPPER(TRIM(@codigo))
        ORDER BY t.vigente_desde ASC, t.registrado_en ASC;
        """;

    private const string SqlListarSegmentos = """
        SELECT s.segmento_id AS SegmentoId,
               s.codigo AS Codigo,
               s.nombre AS Nombre,
               t.tasa_maxima_id AS TasaMaximaId,
               t.norma_id AS NormaId,
               t.tasa_efectiva_maxima AS TasaEfectivaMaxima,
               t.vigente_desde AS VigenteDesde,
               t.vigente_hasta AS VigenteHasta,
               t.registrado_en AS RegistradoEn
        FROM cre_segmento_credito s
        LEFT JOIN cre_tasa_maxima t ON t.segmento_id = s.segmento_id
        WHERE (@segmentoId IS NULL OR s.segmento_id = @segmentoId)
        ORDER BY s.codigo ASC, t.vigente_desde ASC;
        """;

    private const string SqlObtenerNorma = """
        SELECT norma_id AS NormaId,
               nivel_jerarquico AS NivelJerarquico,
               numero AS Numero,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta
        FROM reg_norma
        WHERE norma_id = @normaId
        LIMIT 1;
        """;

    private const string SqlCerrarTasaMaxima = """
        UPDATE cre_tasa_maxima
        SET vigente_hasta = @vigenteHasta
        WHERE tasa_maxima_id = @tasaMaximaId;
        """;

    private const string SqlInsertarSegmento = """
        INSERT INTO cre_segmento_credito (segmento_id, codigo, nombre)
        VALUES (@segmentoId, @codigo, @nombre);
        """;

    private const string SqlInsertarTasaMaxima = """
        INSERT INTO cre_tasa_maxima (
            tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, vigente_hasta, registrado_en
        ) VALUES (
            @tasaMaximaId, @segmentoId, @normaId, @tasaEfectivaMaxima, @vigenteDesde, @vigenteHasta, @registradoEn
        );
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SegmentoCreditoRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<SegmentoCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid segmentoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = (await transaccion.Conexion.QueryAsync<FilaSegmentoConTasa>(new CommandDefinition(
            SqlSegmentoConTasasPorId,
            new { segmentoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        return MaterializarUno(filas);
    }

    /// <inheritdoc />
    public async Task<SegmentoCredito?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var filas = (await transaccion.Conexion.QueryAsync<FilaSegmentoConTasa>(new CommandDefinition(
            SqlSegmentoConTasasPorCodigo,
            new { codigo },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        return MaterializarUno(filas);
    }

    /// <inheritdoc />
    public Task InsertarSegmento(
        ITransaccionUnidadDeTrabajo transaccion,
        SegmentoCredito segmento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(segmento);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarSegmento,
            new
            {
                segmentoId = segmento.SegmentoId,
                codigo = segmento.Codigo,
                nombre = segmento.Nombre,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<NormaResumenRegistro?> ObtenerNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid normaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaNorma>(new CommandDefinition(
            SqlObtenerNorma,
            new { normaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : new NormaResumenRegistro(
                fila.NormaId,
                checked((int)fila.NivelJerarquico),
                fila.Numero,
                fila.VigenteDesde,
                fila.VigenteHasta);
    }

    /// <inheritdoc />
    public Task CerrarTasaMaxima(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tasaMaximaId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlCerrarTasaMaxima,
            new { tasaMaximaId, vigenteHasta },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarTasaMaxima(
        ITransaccionUnidadDeTrabajo transaccion,
        TasaMaxima tasaMaxima,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(tasaMaxima);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarTasaMaxima,
            new
            {
                tasaMaximaId = tasaMaxima.TasaMaximaId,
                segmentoId = tasaMaxima.SegmentoId,
                normaId = tasaMaxima.NormaId,
                tasaEfectivaMaxima = tasaMaxima.TasaEfectivaMaxima.Millonesimas,
                vigenteDesde = tasaMaxima.VigenteDesde,
                vigenteHasta = tasaMaxima.VigenteHasta,
                registradoEn = tasaMaxima.RegistradoEn,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SegmentoCredito>> ListarSegmentosConTasas(
        Guid? segmentoId = null,
        CancellationToken ct = default)
    {
        var filas = await _consultas.Consultar<FilaSegmentoConTasa>(
            SqlListarSegmentos,
            new { segmentoId },
            ct).ConfigureAwait(false);

        var segmentos = new List<SegmentoCredito>();
        foreach (var grupo in filas.GroupBy(static f => (f.SegmentoId, f.Codigo, f.Nombre)))
        {
            segmentos.Add(MaterializarGrupo(grupo.Key.SegmentoId, grupo.Key.Codigo, grupo.Key.Nombre, grupo));
        }

        return segmentos;
    }

    private static SegmentoCredito? MaterializarUno(IReadOnlyList<FilaSegmentoConTasa> filas)
    {
        if (filas.Count == 0)
        {
            return null;
        }

        var primera = filas[0];
        return MaterializarGrupo(primera.SegmentoId, primera.Codigo, primera.Nombre, filas);
    }

    private static SegmentoCredito MaterializarGrupo(
        Guid segmentoId,
        string codigo,
        string nombre,
        IEnumerable<FilaSegmentoConTasa> filas)
    {
        var tasas = filas
            .Where(static f => f.TasaMaximaId is not null && f.NormaId is not null && f.TasaEfectivaMaxima is not null && f.VigenteDesde is not null && f.RegistradoEn is not null)
            .Select(f => TasaMaxima.Rehidratar(
                f.TasaMaximaId!.Value,
                segmentoId,
                f.NormaId!.Value,
                f.TasaEfectivaMaxima!.Value,
                f.VigenteDesde!.Value,
                f.VigenteHasta,
                f.RegistradoEn!.Value))
            .ToArray();

        return SegmentoCredito.Rehidratar(segmentoId, codigo, nombre, tasas);
    }

    private sealed class FilaSegmentoConTasa
    {
        public Guid SegmentoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public Guid? TasaMaximaId { get; init; }
        public Guid? NormaId { get; init; }
        public long? TasaEfectivaMaxima { get; init; }
        public DateOnly? VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public DateTimeOffset? RegistradoEn { get; init; }
    }

    private sealed class FilaNorma
    {
        public Guid NormaId { get; init; }
        public long NivelJerarquico { get; init; }
        public string Numero { get; init; } = string.Empty;
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
    }
}
