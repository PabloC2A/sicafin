using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CalificacionYProvisiones;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="PoliticaProvision"/>
/// (<c>cre_politica_provision</c>; <c>CU-D12.6</c>, <c>SCRUM-96</c>, <c>ADR-035</c>).
/// </summary>
public sealed class PoliticaProvisionRepositorio : IPoliticaProvisionRepositorio
{
    public PoliticaProvisionRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<PoliticaProvision?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid politicaProvisionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT politica_provision_id AS PoliticaProvisionId,
                   matriz_calificacion_id AS MatrizCalificacionId,
                   pct_provision AS PctProvision,
                   resolucion_id AS ResolucionId,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM cre_politica_provision
            WHERE politica_provision_id = @politicaProvisionId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPolitica>(new CommandDefinition(
            sql,
            new { politicaProvisionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<PoliticaProvision?> ObtenerAbiertaPorMatriz(
        ITransaccionUnidadDeTrabajo tx,
        Guid matrizCalificacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT politica_provision_id AS PoliticaProvisionId,
                   matriz_calificacion_id AS MatrizCalificacionId,
                   pct_provision AS PctProvision,
                   resolucion_id AS ResolucionId,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM cre_politica_provision
            WHERE matriz_calificacion_id = @matrizCalificacionId
              AND vigente_hasta IS NULL
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPolitica>(new CommandDefinition(
            sql,
            new { matrizCalificacionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PoliticaProvision>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid? matrizCalificacionId,
        bool soloVigentes,
        DateOnly fechaReferencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT politica_provision_id AS PoliticaProvisionId,
                   matriz_calificacion_id AS MatrizCalificacionId,
                   pct_provision AS PctProvision,
                   resolucion_id AS ResolucionId,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registrado_en AS RegistradoEn
            FROM cre_politica_provision
            WHERE (@matrizCalificacionId IS NULL OR matriz_calificacion_id = @matrizCalificacionId)
              AND (
                  @soloVigentes = 0
                  OR (vigente_desde <= @fechaRef AND (vigente_hasta IS NULL OR vigente_hasta >= @fechaRef))
              )
            ORDER BY matriz_calificacion_id ASC, vigente_desde DESC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaPolitica>(new CommandDefinition(
            sql,
            new
            {
                matrizCalificacionId = matrizCalificacionId is { } id ? id.ToString("D") : null,
                soloVigentes = soloVigentes ? 1 : 0,
                fechaRef = FormatearFecha(fechaReferencia),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        PoliticaProvision politica,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(politica);

        const string sql = """
            INSERT INTO cre_politica_provision (
                politica_provision_id,
                matriz_calificacion_id,
                pct_provision,
                resolucion_id,
                vigente_desde,
                vigente_hasta,
                registrado_en)
            VALUES (
                @politicaProvisionId,
                @matrizCalificacionId,
                @pctProvision,
                @resolucionId,
                @vigenteDesde,
                @vigenteHasta,
                @registradoEn);
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                politicaProvisionId = politica.PoliticaProvisionId,
                matrizCalificacionId = politica.MatrizCalificacionId,
                pctProvision = politica.PctProvision,
                resolucionId = politica.ResolucionId,
                vigenteDesde = FormatearFecha(politica.VigenteDesde),
                vigenteHasta = politica.VigenteHasta is { } h ? FormatearFecha(h) : null,
                registradoEn = FormatearUtc(politica.RegistradoEnUtc),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo tx,
        Guid politicaProvisionId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_politica_provision
            SET vigente_hasta = @vigenteHasta
            WHERE politica_provision_id = @politicaProvisionId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                politicaProvisionId,
                vigenteHasta = FormatearFecha(vigenteHasta),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static PoliticaProvision Mapear(FilaPolitica fila)
    {
        var registradoEn = DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return PoliticaProvision.Rehidratar(
            fila.PoliticaProvisionId,
            fila.MatrizCalificacionId,
            fila.PctProvision,
            fila.ResolucionId,
            fila.VigenteDesde,
            fila.VigenteHasta,
            registradoEn);
    }

    private static string FormatearFecha(DateOnly fecha) =>
        fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatearUtc(DateTimeOffset valor) =>
        valor.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private sealed class FilaPolitica
    {
        public Guid PoliticaProvisionId { get; init; }
        public Guid MatrizCalificacionId { get; init; }
        public long PctProvision { get; init; }
        public Guid? ResolucionId { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public string RegistradoEn { get; init; } = string.Empty;
    }
}
