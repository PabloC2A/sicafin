using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ArticuloNorma"/>
/// (<c>reg_articulo_norma</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ArticuloNormaRepositorio : IArticuloNormaRepositorio
{
    public ArticuloNormaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<ArticuloNorma?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid articuloId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT articulo_id AS ArticuloId,
                   norma_id AS NormaId,
                   numero AS Numero,
                   texto_resumen AS TextoResumen,
                   estado_vigencia AS EstadoVigencia,
                   fecha_derogacion AS FechaDerogacion,
                   norma_derogatoria_id AS NormaDerogatoriaId,
                   ambito AS Ambito
            FROM reg_articulo_norma
            WHERE articulo_id = @articuloId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaArticulo>(new CommandDefinition(
            sql,
            new { articuloId = articuloId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ArticuloNorma>> ListarPorNorma(
        ITransaccionUnidadDeTrabajo tx,
        Guid normaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT articulo_id AS ArticuloId,
                   norma_id AS NormaId,
                   numero AS Numero,
                   texto_resumen AS TextoResumen,
                   estado_vigencia AS EstadoVigencia,
                   fecha_derogacion AS FechaDerogacion,
                   norma_derogatoria_id AS NormaDerogatoriaId,
                   ambito AS Ambito
            FROM reg_articulo_norma
            WHERE norma_id = @normaId
            ORDER BY numero ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaArticulo>(new CommandDefinition(
            sql,
            new { normaId = normaId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ArticuloNorma articulo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(articulo);

        const string sql = """
            INSERT INTO reg_articulo_norma (
                articulo_id, norma_id, numero, texto_resumen,
                estado_vigencia, fecha_derogacion, norma_derogatoria_id, ambito
            ) VALUES (
                @articuloId, @normaId, @numero, @textoResumen,
                @estadoVigencia, @fechaDerogacion, @normaDerogatoriaId, @ambito
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                articuloId = articulo.ArticuloId.ToString("D"),
                normaId = articulo.NormaId.ToString("D"),
                numero = articulo.Numero,
                textoResumen = articulo.TextoResumen,
                estadoVigencia = articulo.EstadoVigenciaComoTexto(),
                fechaDerogacion = articulo.FechaDerogacion is { } f ? f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                normaDerogatoriaId = articulo.NormaDerogatoriaId is { } d ? d.ToString("D") : null,
                ambito = articulo.AmbitoComoTexto(),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarDerogacion(
        ITransaccionUnidadDeTrabajo tx,
        ArticuloNorma articulo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(articulo);

        const string sql = """
            UPDATE reg_articulo_norma
            SET estado_vigencia = @estadoVigencia,
                fecha_derogacion = @fechaDerogacion,
                norma_derogatoria_id = @normaDerogatoriaId
            WHERE articulo_id = @articuloId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                articuloId = articulo.ArticuloId.ToString("D"),
                estadoVigencia = articulo.EstadoVigenciaComoTexto(),
                fechaDerogacion = articulo.FechaDerogacion is { } f ? f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                normaDerogatoriaId = articulo.NormaDerogatoriaId is { } d ? d.ToString("D") : null,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static ArticuloNorma Mapear(FilaArticulo fila)
    {
        var estado = ArticuloNorma.ParsearEstadoVigencia(fila.EstadoVigencia);
        var ambito = ArticuloNorma.ParsearAmbito(fila.Ambito);

        return ArticuloNorma.Reconstruir(
            Guid.Parse(fila.ArticuloId),
            Guid.Parse(fila.NormaId),
            fila.Numero,
            fila.TextoResumen,
            estado.EsExito ? estado.Valor : EstadoVigenciaArticulo.Vigente,
            string.IsNullOrWhiteSpace(fila.FechaDerogacion)
                ? null
                : DateOnly.ParseExact(fila.FechaDerogacion, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.NormaDerogatoriaId) ? null : Guid.Parse(fila.NormaDerogatoriaId),
            ambito.EsExito ? ambito.Valor : AmbitoArticulo.ExpresoCajas);
    }

    private sealed class FilaArticulo
    {
        public string ArticuloId { get; init; } = string.Empty;
        public string NormaId { get; init; } = string.Empty;
        public string Numero { get; init; } = string.Empty;
        public string TextoResumen { get; init; } = string.Empty;
        public string EstadoVigencia { get; init; } = string.Empty;
        public string? FechaDerogacion { get; init; }
        public string? NormaDerogatoriaId { get; init; }
        public string Ambito { get; init; } = string.Empty;
    }
}
