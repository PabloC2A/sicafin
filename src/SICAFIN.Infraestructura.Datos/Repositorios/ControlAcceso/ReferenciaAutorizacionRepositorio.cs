using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Autorizaciones;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

/// <summary>Repositorio Dapper/SQLite para <c>aut_referencia_autorizacion</c>.</summary>
public sealed class ReferenciaAutorizacionRepositorio : IReferenciaAutorizacionRepositorio
{
    private const string SqlSelect = """
        SELECT
            autorizacion_id    AS AutorizacionId,
            referencia         AS Referencia,
            fecha_autorizacion AS FechaAutorizacion,
            emitida_por        AS EmitidaPor,
            documento_id       AS DocumentoId,
            observacion        AS Observacion,
            registrado_por     AS RegistradoPor,
            registrado_en      AS RegistradoEn
        FROM aut_referencia_autorizacion
        """;

    private readonly ConsultaSql _consulta;

    /// <summary>Crea el repositorio.</summary>
    public ReferenciaAutorizacionRepositorio(ConsultaSql consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        _consulta = consulta;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReferenciaAutorizacion autorizacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(autorizacion);

        const string sql = """
            INSERT INTO aut_referencia_autorizacion (
                autorizacion_id, referencia, fecha_autorizacion, emitida_por,
                documento_id, observacion, registrado_por, registrado_en
            ) VALUES (
                @AutorizacionId, @Referencia, @FechaAutorizacion, @EmitidaPor,
                @DocumentoId, @Observacion, @RegistradoPor, @RegistradoEn
            );
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                AutorizacionId = autorizacion.AutorizacionId.ToString("D"),
                autorizacion.Referencia,
                FechaAutorizacion = autorizacion.FechaAutorizacion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                autorizacion.EmitidaPor,
                DocumentoId = autorizacion.DocumentoId?.ToString("D"),
                autorizacion.Observacion,
                RegistradoPor = autorizacion.RegistradoPor.ToString("D"),
                RegistradoEn = autorizacion.RegistradoEn.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ReferenciaAutorizacion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid autorizacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaAutorizacion>(
            tx,
            $"{SqlSelect} WHERE autorizacion_id = @Id",
            new { Id = autorizacionId.ToString("D") },
            ct).ConfigureAwait(false);
        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<ReferenciaAutorizacion?> ObtenerPorId(Guid autorizacionId, CancellationToken ct = default)
    {
        var fila = await _consulta.ConsultarUno<FilaAutorizacion>(
            $"{SqlSelect} WHERE autorizacion_id = @Id",
            new { Id = autorizacionId.ToString("D") },
            ct).ConfigureAwait(false);
        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReferenciaAutorizacion>> Listar(
        string? filtroReferencia = null,
        int limite = 100,
        CancellationToken ct = default)
    {
        var tope = Math.Clamp(limite, 1, 500);
        if (string.IsNullOrWhiteSpace(filtroReferencia))
        {
            var filas = await _consulta.Consultar<FilaAutorizacion>(
                $"{SqlSelect} ORDER BY registrado_en DESC LIMIT @Tope",
                new { Tope = tope },
                ct).ConfigureAwait(false);
            return [.. filas.Select(Mapear)];
        }

        var filasFiltradas = await _consulta.Consultar<FilaAutorizacion>(
            $"{SqlSelect} WHERE referencia LIKE @Patron OR emitida_por LIKE @Patron ORDER BY registrado_en DESC LIMIT @Tope",
            new { Patron = $"%{filtroReferencia.Trim()}%", Tope = tope },
            ct).ConfigureAwait(false);
        return [.. filasFiltradas.Select(Mapear)];
    }

    private static ReferenciaAutorizacion Mapear(FilaAutorizacion f) =>
        ReferenciaAutorizacion.Reconstruir(
            Guid.Parse(f.AutorizacionId),
            f.Referencia,
            string.IsNullOrWhiteSpace(f.FechaAutorizacion)
                ? null
                : DateOnly.ParseExact(f.FechaAutorizacion, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            f.EmitidaPor,
            string.IsNullOrWhiteSpace(f.DocumentoId) ? null : Guid.Parse(f.DocumentoId),
            f.Observacion,
            Guid.Parse(f.RegistradoPor),
            DateTimeOffset.Parse(f.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));

    private sealed class FilaAutorizacion
    {
        public string AutorizacionId { get; set; } = string.Empty;
        public string Referencia { get; set; } = string.Empty;
        public string? FechaAutorizacion { get; set; }
        public string? EmitidaPor { get; set; }
        public string? DocumentoId { get; set; }
        public string? Observacion { get; set; }
        public string RegistradoPor { get; set; } = string.Empty;
        public string RegistradoEn { get; set; } = string.Empty;
    }
}
