using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para resoluciones de comité de crédito, votos individuales y
/// excepciones justificadas (<c>gob_organo</c>, <c>gob_dignatario</c>, <c>gob_resolucion_organo</c>,
/// <c>cre_aprobacion_credito</c>, <c>cre_excepcion_credito</c>; <c>SCRUM-70</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ResolucionComiteRepositorio : IResolucionComiteRepositorio
{
    private const string SqlObtenerDatosOrgano = """
        SELECT organo_id AS OrganoId,
               tipo AS TipoOrgano,
               es_unipersonal AS EsUnipersonalEntero
        FROM gob_organo
        WHERE organo_id = @organoId
        LIMIT 1;
        """;

    private const string SqlObtenerDignatarios = """
        SELECT d.dignatario_id AS DignatarioId,
               d.organo_id AS OrganoId,
               d.socio_id AS SocioId,
               s.persona_id AS PersonaId,
               d.cargo AS Cargo,
               CASE WHEN d.posesion <= @fechaOperativa
                     AND (d.cese IS NULL OR d.cese > @fechaOperativa)
                    THEN 1 ELSE 0 END AS VigenteEntero
        FROM gob_dignatario d
        JOIN per_socio s ON s.socio_id = d.socio_id
        WHERE d.dignatario_id IN @ids;
        """;

    private const string SqlInsertarResolucionOrgano = """
        INSERT INTO gob_resolucion_organo (
            resolucion_id, sesion_id, numero, materia, texto,
            votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id
        ) VALUES (
            @resolucionId, @sesionId, @numero, @materia, @texto,
            @votosFavor, @votosContra, @abstenciones, @votoSecreto, @archivoId
        );
        """;

    private const string SqlInsertarAprobacionCredito = """
        INSERT INTO cre_aprobacion_credito (
            aprobacion_credito_id, solicitud_id, nivel_id, dignatario_id,
            decision, resolucion_id, fecha, conflicto_interes
        ) VALUES (
            @aprobacionCreditoId, @solicitudId, @nivelId, @dignatarioId,
            @decision, @resolucionId, @fechaUtc, @conflictoInteres
        );
        """;

    private const string SqlInsertarExcepcionCredito = """
        INSERT INTO cre_excepcion_credito (
            excepcion_id, solicitud_id, politica_exceptuada, justificacion, aprobado_por, resolucion_id
        ) VALUES (
            @excepcionId, @solicitudId, @politicaExceptuada, @justificacion, @aprobadoPor, @resolucionId
        );
        """;

    private const string SqlListarAprobacionesPorSolicitud = """
        SELECT aprobacion_credito_id AS AprobacionCreditoId,
               solicitud_id AS SolicitudId,
               nivel_id AS NivelId,
               dignatario_id AS DignatarioId,
               decision AS DecisionTexto,
               resolucion_id AS ResolucionId,
               fecha AS FechaTexto,
               conflicto_interes AS ConflictoInteresEntero
        FROM cre_aprobacion_credito
        WHERE solicitud_id = @solicitudId
        ORDER BY fecha ASC, aprobacion_credito_id ASC;
        """;

    private const string SqlObtenerExcepcionPorSolicitud = """
        SELECT excepcion_id AS ExcepcionId,
               solicitud_id AS SolicitudId,
               politica_exceptuada AS PoliticaExceptuada,
               justificacion AS Justificacion,
               aprobado_por AS AprobadoPor,
               resolucion_id AS ResolucionId
        FROM cre_excepcion_credito
        WHERE solicitud_id = @solicitudId
        LIMIT 1;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ResolucionComiteRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<DatosOrganoComite?> ObtenerDatosOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOrgano>(
            transaccion,
            SqlObtenerDatosOrgano,
            new { organoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new DatosOrganoComite(
                fila.OrganoId,
                fila.TipoOrgano,
                fila.EsUnipersonalEntero == 1L);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DatosDignatarioComite>> ObtenerDignatariosPorIds(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyCollection<Guid> dignatarioIds,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(dignatarioIds);

        var ids = dignatarioIds
            .Where(static id => id != Guid.Empty)
            .Distinct()
            .Select(static id => id.ToString("D"))
            .ToArray();

        if (ids.Length == 0)
        {
            return new Dictionary<Guid, DatosDignatarioComite>();
        }

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaDignatario>(
            transaccion,
            SqlObtenerDignatarios,
            new
            {
                ids,
                fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            ct).ConfigureAwait(false);

        return filas.ToDictionary(
            static f => f.DignatarioId,
            static f => new DatosDignatarioComite(
                f.DignatarioId,
                f.OrganoId,
                f.SocioId,
                f.PersonaId,
                f.Cargo,
                f.VigenteEntero == 1L));
    }

    /// <inheritdoc />
    public Task InsertarResolucionOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        ResolucionOrgano resolucion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(resolucion);

        Guid? archivoId = resolucion.ArchivoId == Guid.Empty ? null : resolucion.ArchivoId;

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarResolucionOrgano,
                new
                {
                    resolucionId = resolucion.ResolucionId,
                    sesionId = resolucion.SesionId,
                    numero = resolucion.Numero,
                    materia = resolucion.MateriaComoTexto(),
                    texto = resolucion.Texto,
                    votosFavor = resolucion.VotosFavor,
                    votosContra = resolucion.VotosContra,
                    abstenciones = resolucion.Abstenciones,
                    votoSecreto = resolucion.VotoSecreto ? 1 : 0,
                    archivoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarAprobacionCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        AprobacionCredito aprobacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(aprobacion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarAprobacionCredito,
                new
                {
                    aprobacionCreditoId = aprobacion.AprobacionCreditoId,
                    solicitudId = aprobacion.SolicitudId,
                    nivelId = aprobacion.NivelId,
                    dignatarioId = aprobacion.DignatarioId,
                    decision = aprobacion.DecisionComoTexto(),
                    resolucionId = aprobacion.ResolucionId,
                    fechaUtc = aprobacion.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    conflictoInteres = aprobacion.ConflictoInteres ? 1 : 0,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarExcepcionCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        ExcepcionCredito excepcion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(excepcion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarExcepcionCredito,
                new
                {
                    excepcionId = excepcion.ExcepcionId,
                    solicitudId = excepcion.SolicitudId,
                    politicaExceptuada = excepcion.PoliticaExceptuada,
                    justificacion = excepcion.Justificacion,
                    aprobadoPor = excepcion.AprobadoPor,
                    resolucionId = excepcion.ResolucionId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AprobacionCredito>> ListarAprobacionesPorSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaAprobacion>(
            transaccion,
            SqlListarAprobacionesPorSolicitud,
            new { solicitudId },
            ct).ConfigureAwait(false);

        var lista = new List<AprobacionCredito>(filas.Count);
        foreach (var fila in filas)
        {
            var decision = AprobacionCredito.ParsearDecision(fila.DecisionTexto);
            if (decision.EsFallo)
            {
                throw new InvalidOperationException($"Decisión no reconocida en cre_aprobacion_credito: {fila.DecisionTexto}");
            }

            var fechaUtc = DateTimeOffset.Parse(
                fila.FechaTexto,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

            lista.Add(AprobacionCredito.Reconstruir(
                fila.AprobacionCreditoId,
                fila.SolicitudId,
                fila.NivelId,
                fila.DignatarioId,
                decision.Valor,
                fila.ResolucionId,
                fechaUtc,
                fila.ConflictoInteresEntero == 1L));
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task<ExcepcionCredito?> ObtenerExcepcionPorSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaExcepcion>(
            transaccion,
            SqlObtenerExcepcionPorSolicitud,
            new { solicitudId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : ExcepcionCredito.Reconstruir(
                fila.ExcepcionId,
                fila.SolicitudId,
                fila.PoliticaExceptuada,
                fila.Justificacion ?? string.Empty,
                fila.AprobadoPor ?? Guid.Empty,
                fila.ResolucionId);
    }

    private sealed class FilaOrgano
    {
        public Guid OrganoId { get; init; }
        public string TipoOrgano { get; init; } = string.Empty;
        public long EsUnipersonalEntero { get; init; }
    }

    private sealed class FilaDignatario
    {
        public Guid DignatarioId { get; init; }
        public Guid OrganoId { get; init; }
        public Guid SocioId { get; init; }
        public Guid PersonaId { get; init; }
        public string Cargo { get; init; } = string.Empty;
        public long VigenteEntero { get; init; }
    }

    private sealed class FilaAprobacion
    {
        public Guid AprobacionCreditoId { get; init; }
        public Guid SolicitudId { get; init; }
        public Guid NivelId { get; init; }
        public Guid DignatarioId { get; init; }
        public string DecisionTexto { get; init; } = string.Empty;
        public Guid? ResolucionId { get; init; }
        public string FechaTexto { get; init; } = string.Empty;
        public long ConflictoInteresEntero { get; init; }
    }

    private sealed class FilaExcepcion
    {
        public Guid ExcepcionId { get; init; }
        public Guid SolicitudId { get; init; }
        public string PoliticaExceptuada { get; init; } = string.Empty;
        public string? Justificacion { get; init; }
        public Guid? AprobadoPor { get; init; }
        public Guid? ResolucionId { get; init; }
    }
}
