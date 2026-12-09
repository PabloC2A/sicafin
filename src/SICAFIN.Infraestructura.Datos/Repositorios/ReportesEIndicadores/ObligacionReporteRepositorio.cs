using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Reportes;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ReportesEIndicadores;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ObligacionReporte"/>
/// (<c>rep_obligacion_reporte</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ObligacionReporteRepositorio : IObligacionReporteRepositorio
{
    public ObligacionReporteRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<ObligacionReporte>> ListarPorNorma(
        ITransaccionUnidadDeTrabajo tx,
        Guid? normaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT obligacion_id AS ObligacionId,
                   ente_id AS EnteId,
                   norma_id AS NormaId,
                   estructura_id AS EstructuraId,
                   codigo AS Codigo,
                   periodicidad AS Periodicidad,
                   dia_limite AS DiaLimite,
                   plazo_dias_evento AS PlazoDiasEvento,
                   formato AS Formato
            FROM rep_obligacion_reporte
            WHERE (@normaId IS NULL OR norma_id = @normaId)
            ORDER BY codigo ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaObligacion>(new CommandDefinition(
            sql,
            new { normaId = normaId is { } n ? n.ToString("D") : null },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ObligacionReporte obligacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(obligacion);

        const string sql = """
            INSERT INTO rep_obligacion_reporte (
                obligacion_id, ente_id, norma_id, estructura_id, codigo,
                periodicidad, dia_limite, plazo_dias_evento, formato
            ) VALUES (
                @obligacionId, @enteId, @normaId, @estructuraId, @codigo,
                @periodicidad, @diaLimite, @plazoDiasEvento, @formato
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                obligacionId = obligacion.ObligacionId.ToString("D"),
                enteId = obligacion.EnteId.ToString("D"),
                normaId = obligacion.NormaId.ToString("D"),
                estructuraId = obligacion.EstructuraId is { } e ? e.ToString("D") : null,
                codigo = obligacion.Codigo,
                periodicidad = obligacion.PeriodicidadComoTexto(),
                diaLimite = obligacion.DiaLimite,
                plazoDiasEvento = obligacion.PlazoDiasEvento,
                formato = obligacion.FormatoComoTexto(),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static ObligacionReporte Mapear(FilaObligacion fila)
    {
        var periodicidad = ObligacionReporte.ParsearPeriodicidad(fila.Periodicidad);
        var formato = ObligacionReporte.ParsearFormato(fila.Formato);

        return ObligacionReporte.Reconstruir(
            Guid.Parse(fila.ObligacionId),
            Guid.Parse(fila.EnteId),
            Guid.Parse(fila.NormaId),
            string.IsNullOrWhiteSpace(fila.EstructuraId) ? null : Guid.Parse(fila.EstructuraId),
            fila.Codigo,
            periodicidad.EsExito ? periodicidad.Valor : PeriodicidadReporte.Mensual,
            fila.DiaLimite,
            fila.PlazoDiasEvento,
            formato.EsExito ? formato.Valor : FormatoReporte.Xml);
    }

    private sealed class FilaObligacion
    {
        public string ObligacionId { get; init; } = string.Empty;
        public string EnteId { get; init; } = string.Empty;
        public string NormaId { get; init; } = string.Empty;
        public string? EstructuraId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Periodicidad { get; init; } = string.Empty;
        public int? DiaLimite { get; init; }
        public int PlazoDiasEvento { get; init; }
        public string Formato { get; init; } = string.Empty;
    }
}
