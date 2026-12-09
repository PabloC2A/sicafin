using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="RequisitoDocumental"/>
/// (<c>cre_requisito_documental</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>, <c>ADR-035</c>).
/// </summary>
public sealed class RequisitoDocumentalRepositorio : IRequisitoDocumentalRepositorio
{
    public RequisitoDocumentalRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<bool> ExisteProductoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cre_producto_credito
                WHERE producto_id = @productoId
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { productoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RequisitoDocumental>> ListarPorProducto(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT requisito_documental_id AS RequisitoDocumentalId,
                   producto_id AS ProductoId,
                   documento AS Documento,
                   obligatorio AS Obligatorio,
                   aplica_garante AS AplicaGarante
            FROM cre_requisito_documental
            WHERE producto_id = @productoId
            ORDER BY documento ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaRequisitoDocumental>(new CommandDefinition(
            sql,
            new { productoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas
            .Select(static f => RequisitoDocumental.Reconstruir(
                f.RequisitoDocumentalId,
                f.ProductoId,
                f.Documento,
                f.Obligatorio != 0,
                f.AplicaGarante != 0))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarLote(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<RequisitoDocumental> requisitos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(requisitos);

        if (requisitos.Count == 0)
        {
            return;
        }

        const string sql = """
            INSERT INTO cre_requisito_documental (
                requisito_documental_id,
                producto_id,
                documento,
                obligatorio,
                aplica_garante)
            VALUES (
                @requisitoDocumentalId,
                @productoId,
                @documento,
                @obligatorio,
                @aplicaGarante);
            """;

        foreach (var requisito in requisitos)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    requisitoDocumentalId = requisito.RequisitoDocumentalId,
                    productoId = requisito.ProductoId,
                    documento = requisito.Documento,
                    obligatorio = requisito.Obligatorio ? 1 : 0,
                    aplicaGarante = requisito.AplicaGarante ? 1 : 0,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private sealed class FilaRequisitoDocumental
    {
        public Guid RequisitoDocumentalId { get; init; }
        public Guid ProductoId { get; init; }
        public string Documento { get; init; } = string.Empty;
        public int Obligatorio { get; init; }
        public int AplicaGarante { get; init; }
    }
}
