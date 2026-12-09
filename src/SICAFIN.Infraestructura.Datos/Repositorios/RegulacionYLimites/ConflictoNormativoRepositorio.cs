using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ConflictoNormativo"/>
/// (<c>reg_conflicto_normativo</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ConflictoNormativoRepositorio : IConflictoNormativoRepositorio
{
    public ConflictoNormativoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<ConflictoNormativo>> ListarPorNorma(
        ITransaccionUnidadDeTrabajo tx,
        Guid? normaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT conflicto_id AS ConflictoId,
                   norma_a_id AS NormaAId,
                   norma_b_id AS NormaBId,
                   materia AS Materia,
                   criterio AS Criterio,
                   norma_prevalece_id AS NormaPrevaleceId,
                   fundamento AS Fundamento,
                   fecha_analisis AS FechaAnalisis,
                   analizado_por AS AnalizadoPor
            FROM reg_conflicto_normativo
            WHERE (@normaId IS NULL OR norma_a_id = @normaId OR norma_b_id = @normaId)
            ORDER BY fecha_analisis DESC, materia ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaConflicto>(new CommandDefinition(
            sql,
            new { normaId = normaId is { } n ? n.ToString("D") : null },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ConflictoNormativo conflicto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(conflicto);

        const string sql = """
            INSERT INTO reg_conflicto_normativo (
                conflicto_id, norma_a_id, norma_b_id, materia, criterio,
                norma_prevalece_id, fundamento, fecha_analisis, analizado_por
            ) VALUES (
                @conflictoId, @normaAId, @normaBId, @materia, @criterio,
                @normaPrevaleceId, @fundamento, @fechaAnalisis, @analizadoPor
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                conflictoId = conflicto.ConflictoId.ToString("D"),
                normaAId = conflicto.NormaAId.ToString("D"),
                normaBId = conflicto.NormaBId.ToString("D"),
                materia = conflicto.Materia,
                criterio = conflicto.CriterioComoTexto(),
                normaPrevaleceId = conflicto.NormaPrevaleceId.ToString("D"),
                fundamento = conflicto.Fundamento,
                fechaAnalisis = conflicto.FechaAnalisis.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                analizadoPor = conflicto.AnalizadoPor.ToString("D"),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static ConflictoNormativo Mapear(FilaConflicto fila)
    {
        var criterio = ConflictoNormativo.ParsearCriterio(fila.Criterio);
        return ConflictoNormativo.Reconstruir(
            Guid.Parse(fila.ConflictoId),
            Guid.Parse(fila.NormaAId),
            Guid.Parse(fila.NormaBId),
            fila.Materia,
            criterio.EsExito ? criterio.Valor : CriterioConflictoNormativo.Jerarquia,
            Guid.Parse(fila.NormaPrevaleceId),
            fila.Fundamento,
            DateOnly.ParseExact(fila.FechaAnalisis, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            Guid.Parse(fila.AnalizadoPor));
    }

    private sealed class FilaConflicto
    {
        public string ConflictoId { get; init; } = string.Empty;
        public string NormaAId { get; init; } = string.Empty;
        public string NormaBId { get; init; } = string.Empty;
        public string Materia { get; init; } = string.Empty;
        public string Criterio { get; init; } = string.Empty;
        public string NormaPrevaleceId { get; init; } = string.Empty;
        public string Fundamento { get; init; } = string.Empty;
        public string FechaAnalisis { get; init; } = string.Empty;
        public string AnalizadoPor { get; init; } = string.Empty;
    }
}
