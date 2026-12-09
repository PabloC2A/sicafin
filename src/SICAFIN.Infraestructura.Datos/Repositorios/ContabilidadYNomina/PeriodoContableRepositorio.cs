using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>Repositorio Dapper sobre <c>con_periodo_contable</c> (<c>SCRUM-57</c>).</summary>
public sealed class PeriodoContableRepositorio : IPeriodoContableRepositorio
{
    /// <inheritdoc />
    public async Task<PeriodoContable?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   p.ejercicio_id AS EjercicioId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado,
                   p.cerrado_por AS CerradoPor,
                   p.fecha_cierre AS FechaCierre,
                   p.fecha_validacion_b11 AS FechaValidacionB11
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.periodo_contable_id = @periodoContableId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(sql, new { periodoContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<PeriodoContable?> ObtenerPorEjercicioYMes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ejercicioId,
        int mes,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   p.ejercicio_id AS EjercicioId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado,
                   p.cerrado_por AS CerradoPor,
                   p.fecha_cierre AS FechaCierre,
                   p.fecha_validacion_b11 AS FechaValidacionB11
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.ejercicio_id = @ejercicioId AND p.mes = @mes
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(sql, new { ejercicioId, mes }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PeriodoContable>> ListarPorEjercicio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ejercicioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   p.ejercicio_id AS EjercicioId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado,
                   p.cerrado_por AS CerradoPor,
                   p.fecha_cierre AS FechaCierre,
                   p.fecha_validacion_b11 AS FechaValidacionB11
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.ejercicio_id = @ejercicioId
            ORDER BY p.mes ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaPeriodo>(
            new CommandDefinition(sql, new { ejercicioId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return [.. filas.Select(f => Mapear(f)!)];
    }

    /// <inheritdoc />
    public async Task<int> ContarAsientosEnBorrador(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT COUNT(*)
            FROM con_asiento_contable
            WHERE periodo_contable_id = @periodoContableId
              AND estado = 'BORRADOR';
            """;

        var cantidad = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { periodoContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return checked((int)cantidad);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(periodo);

        const string sql = """
            INSERT INTO con_periodo_contable (
                periodo_contable_id,
                ejercicio_id,
                mes,
                estado,
                fecha_validacion_b11,
                cerrado_por,
                fecha_cierre
            ) VALUES (
                @PeriodoContableId,
                @EjercicioId,
                @Mes,
                @Estado,
                @FechaValidacionB11,
                @CerradoPor,
                @FechaCierre
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    periodo.PeriodoContableId,
                    periodo.EjercicioId,
                    periodo.Mes,
                    Estado = periodo.EstadoSqlite,
                    FechaValidacionB11 = FormatearUtc(periodo.FechaValidacionB11),
                    periodo.CerradoPor,
                    FechaCierre = FormatearUtc(periodo.FechaCierre),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(periodo);

        const string sql = """
            UPDATE con_periodo_contable
            SET estado = @Estado,
                cerrado_por = @CerradoPor,
                fecha_cierre = @FechaCierre
            WHERE periodo_contable_id = @PeriodoContableId;
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    periodo.PeriodoContableId,
                    Estado = periodo.EstadoSqlite,
                    periodo.CerradoPor,
                    FechaCierre = FormatearUtc(periodo.FechaCierre),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static string? FormatearUtc(DateTimeOffset? instante) =>
        instante?.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private static DateTimeOffset? ParsearUtc(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : DateTimeOffset.Parse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private static PeriodoContable? Mapear(FilaPeriodo? fila)
    {
        if (fila is null)
        {
            return null;
        }

        var resultado = PeriodoContable.Rehidratar(
            fila.PeriodoContableId,
            fila.EjercicioId,
            fila.Anio,
            fila.Mes,
            fila.Estado,
            fila.CerradoPor,
            ParsearUtc(fila.FechaCierre),
            ParsearUtc(fila.FechaValidacionB11));

        return resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException(resultado.Error.Mensaje);
    }

    private sealed class FilaPeriodo
    {
        public Guid PeriodoContableId { get; init; }
        public Guid EjercicioId { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public string Estado { get; init; } = string.Empty;
        public Guid? CerradoPor { get; init; }
        public string? FechaCierre { get; init; }
        public string? FechaValidacionB11 { get; init; }
    }
}
