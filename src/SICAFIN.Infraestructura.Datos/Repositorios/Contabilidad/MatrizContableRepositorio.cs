using Dapper;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;

/// <summary>Registra reglas contables con su vigencia.</summary>
public sealed class MatrizContableRepositorio : IMatrizContableRepositorio
{
    public async Task<Resultado<Guid>> Guardar(ITransaccionUnidadDeTrabajo tx, MatrizContable regla, CancellationToken ct)
    {
        const string contexto = """
            SELECT t.modulo AS Modulo, t.codigo AS CodigoTipo, p.tipo AS TipoProducto, c.segmento_id AS SegmentoProducto
            FROM tes_tipo_transaccion t
            LEFT JOIN cmp_producto_financiero p ON p.producto_id = @ProductoId
            LEFT JOIN cre_producto_credito c ON c.producto_id = p.producto_id
            WHERE t.tipo_id = @TipoId;
            """;
        var datos = await tx.Conexion.QuerySingleOrDefaultAsync<FilaContexto>(new CommandDefinition(contexto,
            new { regla.ProductoId, regla.TipoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        var validacion = regla.Validar(datos?.Modulo, datos?.TipoProducto, datos?.SegmentoProducto, datos?.CodigoTipo);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        var id = Guid.CreateVersion7();
        await tx.Conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO con_matriz_contable
                (matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id, vigente_desde)
            VALUES (@id, @TipoId, @Componente, @ProductoId, @SegmentoId, @EstadoCartera, @CuentaDebeId, @CuentaHaberId, @VigenteDesde);
            """, new
        {
            id,
            regla.TipoId,
            regla.Componente,
            regla.ProductoId,
            regla.SegmentoId,
            regla.EstadoCartera,
            regla.CuentaDebeId,
            regla.CuentaHaberId,
            regla.VigenteDesde
        },
            tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return id;
    }

    private sealed class FilaContexto
    {
        public string Modulo { get; init; } = "";
        public string? CodigoTipo { get; init; }
        public string? TipoProducto { get; init; }
        public Guid? SegmentoProducto { get; init; }
    }
}
