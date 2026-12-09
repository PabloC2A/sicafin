using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>reg_jerarquia_normativa</c>
/// (SCRUM-36 Flujo 1a, ADR-035).
/// </summary>
public sealed class JerarquiaNormativaRepositorio : IJerarquiaNormativaRepositorio
{
    private const string SqlColumnas = """
        nivel AS Nivel,
        nombre AS Nombre,
        ejemplo AS Ejemplo
        """;

    private const string SqlObtenerPorNivel = $"""
        SELECT {SqlColumnas}
        FROM reg_jerarquia_normativa
        WHERE nivel = @nivel
        LIMIT 1;
        """;

    private const string SqlListar = $"""
        SELECT {SqlColumnas}
        FROM reg_jerarquia_normativa
        ORDER BY nivel ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_jerarquia_normativa (nivel, nombre, ejemplo)
        VALUES (@nivel, @nombre, @ejemplo);
        """;

    /// <summary>Inicializa el repositorio registrando manejadores SQLite.</summary>
    public JerarquiaNormativaRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<JerarquiaNormativa?> ObtenerPorNivel(
        ITransaccionUnidadDeTrabajo transaccion,
        int nivel,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaJerarquia>(
            transaccion,
            SqlObtenerPorNivel,
            new { nivel },
            ct).ConfigureAwait(false);

        return fila is null ? null : JerarquiaNormativa.Reconstruir(checked((int)fila.Nivel), fila.Nombre, fila.Ejemplo);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<JerarquiaNormativa>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaJerarquia>(
            transaccion,
            SqlListar,
            ct: ct).ConfigureAwait(false);

        return filas
            .Select(f => JerarquiaNormativa.Reconstruir(checked((int)f.Nivel), f.Nombre, f.Ejemplo))
            .ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        JerarquiaNormativa jerarquia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(jerarquia);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    nivel = jerarquia.Nivel,
                    nombre = jerarquia.Nombre,
                    ejemplo = jerarquia.Ejemplo,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed record FilaJerarquia(long Nivel, string Nombre, string Ejemplo);
}
