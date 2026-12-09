using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para el agregado <see cref="Proveedor"/> (<c>per_proveedor</c>;
/// <c>SCRUM-109 / CU-D3.7</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ProveedorRepositorio : IProveedorRepositorio
{
    private const string ColumnasProveedor = """
        SELECT proveedor_id AS ProveedorId,
               persona_id AS PersonaId,
               bien_o_servicio AS BienOServicio,
               es_fondeador AS EsFondeadorEntero,
               estado AS EstadoTexto
        FROM per_proveedor
        """;

    private const string SqlObtenerPorId = $"{ColumnasProveedor}\r\nWHERE proveedor_id = @proveedorId\r\nLIMIT 1;";

    private const string SqlObtenerActivoPorPersonaId =
        $"{ColumnasProveedor}\r\nWHERE persona_id = @personaId\r\n  AND estado = 'ACTIVO'\r\nORDER BY rowid DESC\r\nLIMIT 1;";

    private const string SqlInsertar = """
        INSERT INTO per_proveedor (
            proveedor_id, persona_id, bien_o_servicio, es_fondeador, estado
        ) VALUES (
            @proveedorId, @personaId, @bienOServicio, @esFondeador, @estado
        );
        """;

    private const string SqlActualizarEstado = """
        UPDATE per_proveedor
        SET estado = @estado
        WHERE proveedor_id = @proveedorId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ProveedorRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Proveedor?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid proveedorId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaProveedor>(
            transaccion,
            SqlObtenerPorId,
            new { proveedorId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<Proveedor?> ObtenerActivoPorPersonaId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaProveedor>(
            transaccion,
            SqlObtenerActivoPorPersonaId,
            new { personaId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Proveedor proveedor,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(proveedor);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    proveedorId = proveedor.ProveedorId,
                    personaId = proveedor.PersonaId,
                    bienOServicio = proveedor.BienOServicio,
                    esFondeador = proveedor.EsFondeador ? 1L : 0L,
                    estado = proveedor.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Proveedor proveedor,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(proveedor);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstado,
                new
                {
                    proveedorId = proveedor.ProveedorId,
                    estado = proveedor.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static Proveedor Mapear(FilaProveedor fila)
    {
        var estado = Proveedor.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en per_proveedor: {fila.EstadoTexto}");
        }

        return Proveedor.Reconstruir(
            fila.ProveedorId,
            fila.PersonaId,
            fila.BienOServicio,
            fila.EsFondeadorEntero != 0L,
            estado.Valor);
    }

    private sealed record FilaProveedor(
        Guid ProveedorId,
        Guid PersonaId,
        string BienOServicio,
        long EsFondeadorEntero,
        string EstadoTexto);
}
