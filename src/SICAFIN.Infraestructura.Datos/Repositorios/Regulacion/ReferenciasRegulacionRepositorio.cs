using Dapper;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;

public sealed class ReferenciasRegulacionRepositorio(FabricaConexiones fabrica) : IReferenciasRegulacionRepositorio
{
    public async Task<IReadOnlyList<ReferenciaRegulacion>> Listar(
        TipoReferenciaRegulacion tipo, int limite = 500, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        var tope = Math.Clamp(limite <= 0 ? 500 : limite, 1, 500);
        const string segmentos = """
            SELECT segmento_id AS Id, codigo || ' · ' || nombre AS Etiqueta
            FROM cre_segmento_credito ORDER BY codigo, nombre, segmento_id LIMIT @tope
            """;
        const string matrices = """
            SELECT m.matriz_calificacion_id AS Id,
                CASE m.tipo_activo WHEN 'CARTERA' THEN 'Cartera'
                    WHEN 'CUENTA_POR_COBRAR' THEN 'Cuenta por cobrar'
                    WHEN 'OTRO_ACTIVO' THEN 'Otro activo'
                    WHEN 'INVERSION' THEN 'Inversión'
                    WHEN 'BIEN_ADJUDICADO' THEN 'Bien adjudicado' ELSE m.tipo_activo END
                || ' · ' || m.categoria || ' · ' ||
                CASE m.metodo WHEN 'DIAS_MORA' THEN 'Días de mora'
                    WHEN 'CUALITATIVO' THEN 'Cualitativo'
                    WHEN 'DOCEAVOS' THEN 'Doceavos' ELSE m.metodo END
                || ' · ' || coalesce(s.codigo, 'Sin segmento') || ' · ' || m.vigente_desde AS Etiqueta
            FROM cre_matriz_calificacion m
            LEFT JOIN cre_segmento_credito s ON s.segmento_id = m.segmento_id
            ORDER BY m.tipo_activo, m.categoria, m.metodo, s.codigo, m.vigente_desde, m.matriz_calificacion_id
            LIMIT @tope
            """;
        const string grupos = """
            SELECT grupo_id AS Id, codigo AS Etiqueta
            FROM reg_grupo_caja ORDER BY codigo, grupo_id LIMIT @tope
            """;
        var sql = tipo switch
        {
            TipoReferenciaRegulacion.Segmentos => segmentos,
            TipoReferenciaRegulacion.Matrices => matrices,
            TipoReferenciaRegulacion.Grupos => grupos,
            _ => throw new ArgumentOutOfRangeException(nameof(tipo))
        };
        ct.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var tx = conexion.BeginTransaction(deferred: true);
        var filas = await conexion.QueryAsync<ReferenciaRegulacion>(
            new CommandDefinition(sql, new { tope }, transaction: tx, cancellationToken: ct)).ConfigureAwait(false);
        return filas.AsList();
    }
}
