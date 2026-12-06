using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para solicitudes de crédito y requisitos documentales
/// (<c>cre_solicitud_credito</c>, <c>cre_producto_credito</c>, <c>cre_requisito_documental</c>;
/// <c>SCRUM-68</c>, <c>ADR-035</c>).
/// </summary>
public sealed class SolicitudCreditoRepositorio : ISolicitudCreditoRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT solicitud_id AS SolicitudId,
               socio_id AS SocioId,
               producto_id AS ProductoId,
               version_manual_id AS VersionManualId,
               monto AS Monto,
               plazo_meses AS PlazoMeses,
               destino AS Destino,
               capacidad_pago AS CapacidadPago,
               pct_sobre_activos AS PctSobreActivos,
               socio_es_dignatario AS SocioEsDignatarioEntero,
               resolucion_id AS ResolucionId,
               estado AS Estado
        FROM cre_solicitud_credito
        WHERE solicitud_id = @solicitudId
        LIMIT 1;
        """;

    private const string SqlObtenerGarantesRequeridos = """
        SELECT garantes_requeridos
        FROM cre_producto_credito
        WHERE producto_id = @productoId
        LIMIT 1;
        """;

    private const string SqlListarRequisitosProducto = """
        SELECT requisito_documental_id AS RequisitoDocumentalId,
               producto_id AS ProductoId,
               documento AS Documento,
               obligatorio AS ObligatorioEntero,
               aplica_garante AS AplicaGaranteEntero
        FROM cre_requisito_documental
        WHERE producto_id = @productoId
        ORDER BY obligatorio DESC, aplica_garante ASC, documento ASC, requisito_documental_id ASC;
        """;

    private const string SqlObtenerRequisitoPorId = """
        SELECT requisito_documental_id AS RequisitoDocumentalId,
               producto_id AS ProductoId,
               documento AS Documento,
               obligatorio AS ObligatorioEntero,
               aplica_garante AS AplicaGaranteEntero
        FROM cre_requisito_documental
        WHERE requisito_documental_id = @requisitoDocumentalId
        LIMIT 1;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SolicitudCreditoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<SolicitudCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSolicitud>(
            transaccion,
            SqlObtenerPorId,
            new { solicitudId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var estado = SolicitudCredito.ParsearEstado(fila.Estado);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en cre_solicitud_credito: {fila.Estado}");
        }

        return SolicitudCredito.Reconstruir(
            fila.SolicitudId,
            fila.SocioId,
            fila.ProductoId,
            fila.VersionManualId,
            fila.Monto,
            checked((int)fila.PlazoMeses),
            fila.Destino,
            fila.CapacidadPago,
            fila.PctSobreActivos,
            fila.SocioEsDignatarioEntero == 1L,
            fila.ResolucionId,
            estado.Valor);
    }

    /// <inheritdoc />
    public async Task<int?> ObtenerGarantesRequeridosProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var garantes = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            transaccion,
            SqlObtenerGarantesRequeridos,
            new { productoId },
            ct).ConfigureAwait(false);

        return garantes.HasValue ? checked((int)garantes.Value) : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RequisitoDocumental>> ListarRequisitosDocumentalesProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaRequisito>(
            transaccion,
            SqlListarRequisitosProducto,
            new { productoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => RequisitoDocumental.Reconstruir(
                f.RequisitoDocumentalId,
                f.ProductoId,
                f.Documento,
                f.ObligatorioEntero == 1L,
                f.AplicaGaranteEntero == 1L))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<RequisitoDocumental?> ObtenerRequisitoDocumentalPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoDocumentalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaRequisito>(
            transaccion,
            SqlObtenerRequisitoPorId,
            new { requisitoDocumentalId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : RequisitoDocumental.Reconstruir(
                fila.RequisitoDocumentalId,
                fila.ProductoId,
                fila.Documento,
                fila.ObligatorioEntero == 1L,
                fila.AplicaGaranteEntero == 1L);
    }

    private sealed class FilaSolicitud
    {
        public Guid SolicitudId { get; init; }
        public Guid SocioId { get; init; }
        public Guid ProductoId { get; init; }
        public Guid VersionManualId { get; init; }
        public Dinero Monto { get; init; }
        public long PlazoMeses { get; init; }
        public string Destino { get; init; } = string.Empty;
        public Dinero CapacidadPago { get; init; }
        public Tasa PctSobreActivos { get; init; }
        public long SocioEsDignatarioEntero { get; init; }
        public Guid? ResolucionId { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaRequisito
    {
        public Guid RequisitoDocumentalId { get; init; }
        public Guid ProductoId { get; init; }
        public string Documento { get; init; } = string.Empty;
        public long ObligatorioEntero { get; init; }
        public long AplicaGaranteEntero { get; init; }
    }
}
