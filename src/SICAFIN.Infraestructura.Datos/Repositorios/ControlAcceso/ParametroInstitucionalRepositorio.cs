using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

/// <summary>Repositorio Dapper/SQLite para <c>cfg_parametro_institucional</c>.</summary>
public sealed class ParametroInstitucionalRepositorio : IParametroInstitucionalRepositorio
{
    private const string SqlSelect = """
        SELECT
            parametro_institucional_id AS ParametroInstitucionalId,
            codigo                     AS Codigo,
            valor                      AS Valor,
            unidad                     AS Unidad,
            vigente_desde              AS VigenteDesde,
            vigente_hasta              AS VigenteHasta,
            referencia_origen          AS ReferenciaOrigen,
            autorizacion_id            AS AutorizacionId,
            registrado_por             AS RegistradoPor,
            registrado_en              AS RegistradoEn
        FROM cfg_parametro_institucional
        """;

    private readonly ConsultaSql _consulta;

    public ParametroInstitucionalRepositorio(ConsultaSql consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        _consulta = consulta;
    }

    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ParametroInstitucional parametro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(parametro);

        const string sql = """
            INSERT INTO cfg_parametro_institucional (
                parametro_institucional_id, codigo, valor, unidad, vigente_desde, vigente_hasta,
                referencia_origen, autorizacion_id, registrado_por, registrado_en
            ) VALUES (
                @ParametroInstitucionalId, @Codigo, @Valor, @Unidad, @VigenteDesde, @VigenteHasta,
                @ReferenciaOrigen, @AutorizacionId, @RegistradoPor, @RegistradoEn
            );
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                ParametroInstitucionalId = parametro.ParametroInstitucionalId.ToString("D"),
                parametro.Codigo,
                parametro.Valor,
                parametro.Unidad,
                VigenteDesde = parametro.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = parametro.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                parametro.ReferenciaOrigen,
                AutorizacionId = parametro.AutorizacionId?.ToString("D"),
                RegistradoPor = parametro.RegistradoPor.ToString("D"),
                RegistradoEn = parametro.RegistradoEn.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    public async Task<ParametroInstitucional?> ObtenerVigente(
        string codigo,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        var sql = $"""
            {SqlSelect}
            WHERE codigo = @Codigo
              AND vigente_desde <= @Fecha
              AND (vigente_hasta IS NULL OR vigente_hasta >= @Fecha)
            ORDER BY vigente_desde DESC
            LIMIT 1
            """;

        var fila = await _consulta.ConsultarUno<FilaParametro>(
            sql,
            new
            {
                Codigo = codigo,
                Fecha = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    public async Task<IReadOnlyList<ParametroInstitucional>> Listar(
        string? codigo = null,
        int limite = 200,
        CancellationToken ct = default)
    {
        var tope = Math.Clamp(limite, 1, 500);
        if (string.IsNullOrWhiteSpace(codigo))
        {
            var filas = await _consulta.Consultar<FilaParametro>(
                $"{SqlSelect} ORDER BY codigo ASC, vigente_desde DESC LIMIT @Tope",
                new { Tope = tope },
                ct).ConfigureAwait(false);
            return [.. filas.Select(Mapear)];
        }

        var filasFiltradas = await _consulta.Consultar<FilaParametro>(
            $"{SqlSelect} WHERE codigo = @Codigo ORDER BY vigente_desde DESC LIMIT @Tope",
            new { Codigo = codigo.Trim(), Tope = tope },
            ct).ConfigureAwait(false);
        return [.. filasFiltradas.Select(Mapear)];
    }

    private static ParametroInstitucional Mapear(FilaParametro fila) =>
        ParametroInstitucional.Reconstruir(
            Guid.Parse(fila.ParametroInstitucionalId),
            fila.Codigo,
            fila.Valor,
            fila.Unidad,
            DateOnly.ParseExact(fila.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.VigenteHasta)
                ? null
                : DateOnly.ParseExact(fila.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            fila.ReferenciaOrigen,
            string.IsNullOrWhiteSpace(fila.AutorizacionId) ? null : Guid.Parse(fila.AutorizacionId),
            Guid.Parse(fila.RegistradoPor),
            DateTimeOffset.Parse(fila.RegistradoEn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));

    private sealed record FilaParametro(
        string ParametroInstitucionalId,
        string Codigo,
        long Valor,
        string Unidad,
        string VigenteDesde,
        string? VigenteHasta,
        string? ReferenciaOrigen,
        string? AutorizacionId,
        string RegistradoPor,
        string RegistradoEn);
}
