using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="Norma"/>
/// (<c>reg_norma</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>, <c>ADR-035</c>).
/// </summary>
public sealed class NormaRepositorio : INormaRepositorio
{
    public NormaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<Norma?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid normaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT norma_id AS NormaId,
                   ente_id AS EnteId,
                   nivel_jerarquico AS NivelJerarquico,
                   tipo_norma AS TipoNorma,
                   norma_superior_id AS NormaSuperiorId,
                   ubicacion_codificacion AS UbicacionCodificacion,
                   numero AS Numero,
                   titulo AS Titulo,
                   fecha_expedicion AS FechaExpedicion,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registro_oficial AS RegistroOficial,
                   url_fuente AS UrlFuente
            FROM reg_norma
            WHERE norma_id = @normaId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaNorma>(new CommandDefinition(
            sql,
            new { normaId = normaId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Norma>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid? enteId,
        bool soloVigentes,
        DateOnly fechaReferencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT norma_id AS NormaId,
                   ente_id AS EnteId,
                   nivel_jerarquico AS NivelJerarquico,
                   tipo_norma AS TipoNorma,
                   norma_superior_id AS NormaSuperiorId,
                   ubicacion_codificacion AS UbicacionCodificacion,
                   numero AS Numero,
                   titulo AS Titulo,
                   fecha_expedicion AS FechaExpedicion,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   registro_oficial AS RegistroOficial,
                   url_fuente AS UrlFuente
            FROM reg_norma
            WHERE (@enteId IS NULL OR ente_id = @enteId)
              AND (@soloVigentes = 0 OR (vigente_desde <= @fechaRef AND (vigente_hasta IS NULL OR vigente_hasta >= @fechaRef)))
            ORDER BY nivel_jerarquico ASC, vigente_desde DESC, numero ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaNorma>(new CommandDefinition(
            sql,
            new
            {
                enteId = enteId is { } e ? e.ToString("D") : null,
                soloVigentes = soloVigentes ? 1 : 0,
                fechaRef = fechaReferencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT fecha_negocio
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var texto = await tx.Conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            sql,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        Norma norma,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(norma);

        const string sql = """
            INSERT INTO reg_norma (
                norma_id, ente_id, nivel_jerarquico, tipo_norma, norma_superior_id,
                ubicacion_codificacion, numero, titulo, fecha_expedicion,
                vigente_desde, vigente_hasta, registro_oficial, url_fuente
            ) VALUES (
                @normaId, @enteId, @nivelJerarquico, @tipoNorma, @normaSuperiorId,
                @ubicacionCodificacion, @numero, @titulo, @fechaExpedicion,
                @vigenteDesde, @vigenteHasta, @registroOficial, @urlFuente
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                normaId = norma.NormaId.ToString("D"),
                enteId = norma.EnteId.ToString("D"),
                nivelJerarquico = norma.NivelJerarquico,
                tipoNorma = norma.TipoNormaComoTexto(),
                normaSuperiorId = norma.NormaSuperiorId is { } sup ? sup.ToString("D") : null,
                ubicacionCodificacion = norma.UbicacionCodificacion,
                numero = norma.Numero,
                titulo = norma.Titulo,
                fechaExpedicion = norma.FechaExpedicion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                vigenteDesde = norma.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                vigenteHasta = norma.VigenteHasta is { } h ? h.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                registroOficial = norma.RegistroOficial,
                urlFuente = norma.UrlFuente,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static Norma Mapear(FilaNorma fila)
    {
        var tipo = Norma.ParsearTipoNorma(fila.TipoNorma);
        return Norma.Reconstruir(
            Guid.Parse(fila.NormaId),
            Guid.Parse(fila.EnteId),
            fila.NivelJerarquico,
            tipo.EsExito ? tipo.Valor : TipoNorma.Resolucion,
            string.IsNullOrWhiteSpace(fila.NormaSuperiorId) ? null : Guid.Parse(fila.NormaSuperiorId),
            fila.UbicacionCodificacion,
            fila.Numero,
            fila.Titulo,
            DateOnly.ParseExact(fila.FechaExpedicion, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateOnly.ParseExact(fila.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.VigenteHasta)
                ? null
                : DateOnly.ParseExact(fila.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            fila.RegistroOficial,
            fila.UrlFuente);
    }

    private sealed class FilaNorma
    {
        public string NormaId { get; init; } = string.Empty;
        public string EnteId { get; init; } = string.Empty;
        public int NivelJerarquico { get; init; }
        public string TipoNorma { get; init; } = string.Empty;
        public string? NormaSuperiorId { get; init; }
        public string UbicacionCodificacion { get; init; } = string.Empty;
        public string Numero { get; init; } = string.Empty;
        public string Titulo { get; init; } = string.Empty;
        public string FechaExpedicion { get; init; } = string.Empty;
        public string VigenteDesde { get; init; } = string.Empty;
        public string? VigenteHasta { get; init; }
        public string RegistroOficial { get; init; } = string.Empty;
        public string UrlFuente { get; init; } = string.Empty;
    }
}
