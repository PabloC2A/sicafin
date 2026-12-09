using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;

/// <summary>
/// Repositorio SQL directo con Dapper para verificaciones de requisitos del cargo
/// (<c>gob_verificacion_requisito</c>, <c>gob_dignatario</c>; <c>SCRUM-107</c>, <c>ADR-035</c>).
/// </summary>
public sealed class VerificacionRequisitoRepositorio : IVerificacionRequisitoRepositorio
{
    private const string SqlObtenerDignatario = """
        SELECT d.dignatario_id AS DignatarioId,
               d.cargo AS Cargo,
               d.cese AS CeseTexto,
               o.organo_id AS OrganoId,
               o.tipo AS TipoOrgano,
               o.es_unipersonal AS EsUnipersonalEntero,
               o.modalidad_asamblea AS ModalidadAsamblea
        FROM gob_dignatario d
        JOIN gob_organo o ON o.organo_id = d.organo_id
        WHERE d.dignatario_id = @dignatarioId
        LIMIT 1;
        """;

    private const string SqlListarPorDignatario = """
        SELECT dignatario_id AS DignatarioId,
               requisito_id AS RequisitoId,
               fecha AS Fecha,
               cumple AS CumpleEntero,
               archivo_id AS ArchivoId,
               responsable_id AS ResponsableId,
               observacion AS Observacion
        FROM gob_verificacion_requisito
        WHERE dignatario_id = @dignatarioId
        ORDER BY fecha ASC, verificacion_id ASC;
        """;

    private const string SqlContarComposicionOrgano = """
        SELECT COALESCE(SUM(CASE WHEN d.calidad = 'PRINCIPAL' THEN 1 ELSE 0 END), 0) AS Principales,
               COALESCE(SUM(CASE WHEN d.calidad = 'SUPLENTE' THEN 1 ELSE 0 END), 0) AS Suplentes
        FROM gob_dignatario d
        WHERE d.organo_id = @organoId
          AND d.cese IS NULL
          AND d.cargo IN ('PRESIDENTE', 'VICEPRESIDENTE', 'SECRETARIO', 'VOCAL');
        """;

    private const string SqlFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlFechaOperativaLectura = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado IN ('ABIERTA', 'EN_CIERRE')
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlPoliticaRetencionExiste = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aud_politica_retencion
            WHERE politica_retencion_id = @politicaRetencionId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertar = """
        INSERT INTO gob_verificacion_requisito (
            verificacion_id, dignatario_id, requisito_id, fecha, cumple, archivo_id, responsable_id, observacion
        ) VALUES (
            @verificacionId, @dignatarioId, @requisitoId, @fecha, @cumple, @archivoId, @responsableId, @observacion
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public VerificacionRequisitoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<DignatarioContexto?> ObtenerDignatario(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid dignatarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDignatario>(
            transaccion,
            SqlObtenerDignatario,
            new { dignatarioId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipoOrgano = Organo.ParsearTipo(fila.TipoOrgano);
        var modalidad = Organo.ParsearModalidadAsamblea(fila.ModalidadAsamblea);
        if (tipoOrgano.EsFallo || modalidad.EsFallo)
        {
            throw new InvalidOperationException("Los valores almacenados del órgano del dignatario no son válidos.");
        }

        var organo = Organo.Reconstruir(
            fila.OrganoId,
            tipoOrgano.Valor,
            fila.EsUnipersonalEntero == 1L,
            modalidad.Valor);

        var dignatario = Dignatario.Crear(fila.DignatarioId, fila.Cargo, organo);
        if (dignatario.EsFallo)
        {
            throw new InvalidOperationException($"Los valores almacenados del dignatario no son válidos: {dignatario.Error.Codigo}");
        }

        return new DignatarioContexto(dignatario.Valor, string.IsNullOrWhiteSpace(fila.CeseTexto));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VerificacionRequisito>> ListarPorDignatario(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid dignatarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<FilaVerificacion>(
            new CommandDefinition(
                SqlListarPorDignatario,
                new { dignatarioId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return filas
            .Select(f => new VerificacionRequisito(
                f.DignatarioId,
                f.RequisitoId,
                f.Fecha,
                f.CumpleEntero == 1L,
                f.ArchivoId ?? Guid.Empty,
                f.ResponsableId,
                f.Observacion))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<ComposicionOrganoConteo> ContarComposicionOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaComposicion>(
            transaccion,
            SqlContarComposicionOrgano,
            new { organoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? new ComposicionOrganoConteo(0, 0)
            : new ComposicionOrganoConteo(checked((int)fila.Principales), checked((int)fila.Suplentes));
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativa(
        ITransaccionUnidadDeTrabajo transaccion,
        bool soloAbierta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            soloAbierta ? SqlFechaOperativaAbierta : SqlFechaOperativaLectura,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlPoliticaRetencionExiste,
            new { politicaRetencionId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid verificacionId,
        VerificacionRequisito verificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(verificacion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    verificacionId,
                    dignatarioId = verificacion.DignatarioId,
                    requisitoId = verificacion.RequisitoId,
                    fecha = verificacion.Fecha,
                    cumple = verificacion.Cumple ? 1 : 0,
                    archivoId = verificacion.ArchivoId == Guid.Empty ? (Guid?)null : verificacion.ArchivoId,
                    responsableId = verificacion.ResponsableId,
                    observacion = verificacion.Observacion,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed class FilaDignatario
    {
        public Guid DignatarioId { get; init; }
        public string Cargo { get; init; } = string.Empty;
        public string? CeseTexto { get; init; }
        public Guid OrganoId { get; init; }
        public string TipoOrgano { get; init; } = string.Empty;
        public long EsUnipersonalEntero { get; init; }
        public string ModalidadAsamblea { get; init; } = string.Empty;
    }

    private sealed class FilaVerificacion
    {
        public Guid DignatarioId { get; init; }
        public Guid RequisitoId { get; init; }
        public DateOnly Fecha { get; init; }
        public long CumpleEntero { get; init; }
        public Guid? ArchivoId { get; init; }
        public Guid ResponsableId { get; init; }
        public string? Observacion { get; init; }
    }

    private sealed class FilaComposicion
    {
        public long Principales { get; init; }
        public long Suplentes { get; init; }
    }
}
