using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para expedientes de crédito
/// (<c>cre_expediente_credito</c>; <c>SCRUM-68</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ExpedienteCreditoRepositorio(IDocumentoCreditoRepositorio documentos)
    : IExpedienteCreditoRepositorio
{
    private const string SqlObtenerPorSolicitud = """
        SELECT expediente_credito_id AS ExpedienteCreditoId,
               solicitud_id AS SolicitudId,
               ubicacion_fisica AS UbicacionFisica,
               estado AS Estado,
               fecha_cierre AS FechaCierre
        FROM cre_expediente_credito
        WHERE solicitud_id = @solicitudId
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO cre_expediente_credito (
            expediente_credito_id, solicitud_id, ubicacion_fisica, estado, fecha_cierre
        ) VALUES (
            @expedienteCreditoId, @solicitudId, @ubicacionFisica, @estado, @fechaCierre
        );
        """;

    private const string SqlActualizarEstado = """
        UPDATE cre_expediente_credito
        SET estado = @estado,
            fecha_cierre = @fechaCierre
        WHERE expediente_credito_id = @expedienteCreditoId;
        """;

    private const string SqlPoliticaRetencionExiste = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aud_politica_retencion
            WHERE politica_retencion_id = @politicaRetencionId
        ) THEN 1 ELSE 0 END;
        """;

    private readonly IDocumentoCreditoRepositorio _documentos =
        documentos ?? throw new ArgumentNullException(nameof(documentos));

    /// <summary>Inicializa el repositorio usando la implementación concreta de documentos de crédito.</summary>
    public ExpedienteCreditoRepositorio()
        : this(new DocumentoCreditoRepositorio())
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<ExpedienteCredito?> ObtenerPorSolicitudId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        IReadOnlyList<RequisitoDocumental> requisitosProducto,
        bool requiereGarante,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(requisitosProducto);
        ManejadoresDeTipo.Registrar();

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaExpediente>(
            transaccion,
            SqlObtenerPorSolicitud,
            new { solicitudId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var estado = ExpedienteCredito.ParsearEstado(fila.Estado);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en cre_expediente_credito: {fila.Estado}");
        }

        var docs = await _documentos.ListarPorExpedienteId(transaccion, fila.ExpedienteCreditoId, ct).ConfigureAwait(false);

        return ExpedienteCredito.Reconstruir(
            fila.ExpedienteCreditoId,
            fila.SolicitudId,
            fila.UbicacionFisica,
            estado.Valor,
            fila.FechaCierre,
            requisitosProducto,
            docs,
            requiereGarante);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ExpedienteCredito expediente,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(expediente);
        ManejadoresDeTipo.Registrar();

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    expedienteCreditoId = expediente.ExpedienteCreditoId,
                    solicitudId = expediente.SolicitudId,
                    ubicacionFisica = expediente.UbicacionFisica,
                    estado = expediente.EstadoComoTexto(),
                    fechaCierre = expediente.FechaCierre,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        ExpedienteCredito expediente,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(expediente);
        ManejadoresDeTipo.Registrar();

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstado,
                new
                {
                    expedienteCreditoId = expediente.ExpedienteCreditoId,
                    estado = expediente.EstadoComoTexto(),
                    fechaCierre = expediente.FechaCierre,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlPoliticaRetencionExiste,
            new { politicaRetencionId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    private sealed class FilaExpediente
    {
        public Guid ExpedienteCreditoId { get; init; }
        public Guid SolicitudId { get; init; }
        public string UbicacionFisica { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public DateOnly? FechaCierre { get; init; }
    }
}
