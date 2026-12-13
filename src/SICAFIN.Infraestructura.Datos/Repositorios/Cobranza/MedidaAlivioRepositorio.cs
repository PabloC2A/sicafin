using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="MedidaAlivio"/> (<c>cre_medida_alivio</c>)
/// y <see cref="TerritorioAlivio"/> (<c>cre_medida_alivio_territorio</c>).
/// </summary>
public sealed class MedidaAlivioRepositorio : IMedidaAlivioRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT m.medida_id AS MedidaId,
               m.norma_id AS NormaId,
               m.codigo_reporte AS CodigoReporte,
               m.aplicable_desde AS AplicableDesde,
               m.aplicable_hasta AS AplicableHasta,
               m.reportar_hasta AS ReportarHasta,
               t.provincia_id AS ProvinciaId,
               t.canton_id AS CantonId,
               t.parroquia_id AS ParroquiaId
        FROM cre_medida_alivio m
        LEFT JOIN cre_medida_alivio_territorio t ON t.medida_id = m.medida_id
        WHERE m.medida_id = @medidaId
        ORDER BY t.provincia_id ASC, COALESCE(t.canton_id, '') ASC, COALESCE(t.parroquia_id, '') ASC;
        """;

    private const string SqlListarMedidas = """
        SELECT m.medida_id AS MedidaId,
               m.norma_id AS NormaId,
               m.codigo_reporte AS CodigoReporte,
               m.aplicable_desde AS AplicableDesde,
               m.aplicable_hasta AS AplicableHasta,
               m.reportar_hasta AS ReportarHasta,
               t.provincia_id AS ProvinciaId,
               t.canton_id AS CantonId,
               t.parroquia_id AS ParroquiaId
        FROM cre_medida_alivio m
        LEFT JOIN cre_medida_alivio_territorio t ON t.medida_id = m.medida_id
        WHERE @soloVigentes = 0
           OR (
               m.aplicable_desde <= COALESCE(@fechaConsulta, (SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') ORDER BY fecha_negocio DESC LIMIT 1))
               AND (m.aplicable_hasta IS NULL OR m.aplicable_hasta >= COALESCE(@fechaConsulta, (SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') ORDER BY fecha_negocio DESC LIMIT 1)))
           )
        ORDER BY m.aplicable_desde DESC, m.codigo_reporte ASC, t.provincia_id ASC, COALESCE(t.canton_id, '') ASC, COALESCE(t.parroquia_id, '') ASC;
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

    private const string SqlExisteTerritorio = """
        SELECT EXISTS (
            SELECT 1
            FROM reg_provincia p
            WHERE p.provincia_id = @provinciaId
              AND (@cantonId IS NULL OR EXISTS (
                  SELECT 1 FROM reg_canton c
                  WHERE c.canton_id = @cantonId AND c.provincia_id = p.provincia_id
              ))
              AND (@parroquiaId IS NULL OR EXISTS (
                  SELECT 1 FROM reg_parroquia pa
                  WHERE pa.parroquia_id = @parroquiaId AND pa.canton_id = @cantonId
              ))
        );
        """;

    private const string SqlInsertarMedida = """
        INSERT INTO cre_medida_alivio (
            medida_id, norma_id, codigo_reporte, aplicable_desde, aplicable_hasta, reportar_hasta
        ) VALUES (
            @medidaId, @normaId, @codigoReporte, @aplicableDesde, @aplicableHasta, @reportarHasta
        );
        """;

    private const string SqlInsertarTerritorio = """
        INSERT INTO cre_medida_alivio_territorio (
            medida_id, provincia_id, canton_id, parroquia_id
        ) VALUES (
            @medidaId, @provinciaId, @cantonId, @parroquiaId
        );
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public MedidaAlivioRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<MedidaAlivio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid medidaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = (await transaccion.Conexion.QueryAsync<FilaMedidaConTerritorio>(new CommandDefinition(
            SqlObtenerPorId,
            new { medidaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        if (filas.Length == 0)
        {
            return null;
        }

        var primera = filas[0];
        return Materializar(primera, filas);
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
    public async Task<bool> ExisteTerritorio(
        ITransaccionUnidadDeTrabajo transaccion,
        string provinciaId,
        string? cantonId,
        string? parroquiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(provinciaId);

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            SqlExisteTerritorio,
            new { provinciaId, cantonId, parroquiaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        MedidaAlivio medida,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(medida);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarMedida,
            new
            {
                medidaId = medida.MedidaId,
                normaId = medida.NormaId,
                codigoReporte = medida.CodigoReporte,
                aplicableDesde = medida.AplicableDesde,
                aplicableHasta = medida.AplicableHasta,
                reportarHasta = medida.ReportarHasta,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var territorio in medida.Territorios)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarTerritorio,
                new
                {
                    medidaId = territorio.MedidaId,
                    provinciaId = territorio.ProvinciaId,
                    cantonId = territorio.CantonId,
                    parroquiaId = territorio.ParroquiaId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MedidaAlivio>> ListarMedidas(
        bool soloVigentes = true,
        DateOnly? fechaConsulta = null,
        CancellationToken ct = default)
    {
        var filas = await _consultas.Consultar<FilaMedidaConTerritorio>(
            SqlListarMedidas,
            new
            {
                soloVigentes = soloVigentes ? 1 : 0,
                fechaConsulta,
            },
            ct).ConfigureAwait(false);

        var medidas = new List<MedidaAlivio>();
        foreach (var grupo in filas.GroupBy(static f => f.MedidaId))
        {
            var primera = grupo.First();
            medidas.Add(Materializar(primera, grupo));
        }

        return medidas;
    }

    private static MedidaAlivio Materializar(
        FilaMedidaConTerritorio cabecera,
        IEnumerable<FilaMedidaConTerritorio> filas)
    {
        var territorios = filas
            .Where(static f => !string.IsNullOrWhiteSpace(f.ProvinciaId))
            .Select(f => TerritorioAlivio.Rehidratar(
                cabecera.MedidaId,
                f.ProvinciaId!,
                f.CantonId,
                f.ParroquiaId))
            .ToArray();

        return MedidaAlivio.Rehidratar(
            cabecera.MedidaId,
            cabecera.NormaId,
            cabecera.CodigoReporte,
            cabecera.AplicableDesde,
            cabecera.AplicableHasta,
            cabecera.ReportarHasta,
            territorios);
    }

    private sealed class FilaMedidaConTerritorio
    {
        public Guid MedidaId { get; init; }
        public Guid NormaId { get; init; }
        public string CodigoReporte { get; init; } = string.Empty;
        public DateOnly AplicableDesde { get; init; }
        public DateOnly? AplicableHasta { get; init; }
        public DateOnly? ReportarHasta { get; init; }
        public string? ProvinciaId { get; init; }
        public string? CantonId { get; init; }
        public string? ParroquiaId { get; init; }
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
