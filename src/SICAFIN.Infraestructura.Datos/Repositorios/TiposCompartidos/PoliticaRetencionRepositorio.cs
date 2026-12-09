using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>aud_politica_retencion</c>
/// (SCRUM-36 Flujo 1a, ADR-035).
/// </summary>
public sealed class PoliticaRetencionRepositorio : IPoliticaRetencionRepositorio
{
    private const string SqlListar = """
        SELECT
            politica_retencion_id AS PoliticaRetencionId,
            tipo_registro AS TipoRegistro,
            soporte AS Soporte,
            evento_inicio AS EventoInicio,
            anios AS Anios,
            articulo_id AS ArticuloId
        FROM aud_politica_retencion
        ORDER BY tipo_registro ASC, soporte ASC;
        """;

    private const string SqlArticuloExiste = """
        SELECT 1
        FROM reg_articulo_norma
        WHERE articulo_id = @articuloId
          AND estado_vigencia = 'VIGENTE'
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO aud_politica_retencion (
            politica_retencion_id, tipo_registro, soporte, evento_inicio, anios, articulo_id
        ) VALUES (
            @politicaRetencionId, @tipoRegistro, @soporte, @eventoInicio, @anios, @articuloId
        );
        """;

    /// <summary>Inicializa el repositorio registrando manejadores SQLite.</summary>
    public PoliticaRetencionRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PoliticaRetencion>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaPolitica>(
            transaccion,
            SqlListar,
            ct: ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public async Task<bool> ArticuloExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid articuloId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<int?>(
            transaccion,
            SqlArticuloExiste,
            new { articuloId },
            ct).ConfigureAwait(false);

        return existe.HasValue;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        PoliticaRetencion politica,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(politica);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    politicaRetencionId = politica.PoliticaRetencionId,
                    tipoRegistro = politica.TipoRegistro,
                    soporte = politica.SoporteComoTexto(),
                    eventoInicio = politica.EventoInicio,
                    anios = politica.Anios,
                    articuloId = politica.ArticuloId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static PoliticaRetencion Mapear(FilaPolitica f)
    {
        var soporte = PoliticaRetencion.ParsearSoporte(f.Soporte);
        if (soporte.EsFallo)
        {
            throw new InvalidOperationException($"Soporte no reconocido en aud_politica_retencion: {f.Soporte}");
        }

        return PoliticaRetencion.Reconstruir(
            f.PoliticaRetencionId,
            f.TipoRegistro,
            soporte.Valor,
            f.EventoInicio,
            checked((int)f.Anios),
            f.ArticuloId);
    }

    private sealed record FilaPolitica(
        Guid PoliticaRetencionId,
        string TipoRegistro,
        string Soporte,
        string EventoInicio,
        long Anios,
        Guid ArticuloId);
}
