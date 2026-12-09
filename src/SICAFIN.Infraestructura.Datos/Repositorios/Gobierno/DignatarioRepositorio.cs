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
/// Repositorio SQL directo con Dapper para dignatarios (<c>gob_dignatario</c>;
/// <c>SCRUM-106 / CU-D4.1</c>, <c>ADR-035</c>).
/// </summary>
public sealed class DignatarioRepositorio : IDignatarioRepositorio
{
    private const string SqlObtenerSocio = """
        SELECT s.socio_id AS SocioId,
               s.persona_id AS PersonaId,
               s.numero_socio AS NumeroSocio,
               s.estado AS Estado,
               p.identificacion AS Identificacion,
               COALESCE(NULLIF(TRIM(COALESCE(p.nombres, '') || ' ' || COALESCE(p.apellidos, '')), ''), p.razon_social, p.identificacion) AS NombreCompleto
        FROM per_socio s
        JOIN per_persona p ON p.persona_id = s.persona_id
        WHERE s.socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlObtenerPersona = """
        SELECT p.persona_id AS PersonaId,
               p.identificacion AS Identificacion,
               COALESCE(NULLIF(TRIM(COALESCE(p.nombres, '') || ' ' || COALESCE(p.apellidos, '')), ''), p.razon_social, p.identificacion) AS NombreCompleto
        FROM per_persona p
        WHERE p.persona_id = @personaId
        LIMIT 1;
        """;

    private const string SqlObtenerResolucionPorId = """
        SELECT r.resolucion_id AS ResolucionId,
               r.sesion_id AS SesionId,
               s.organo_id AS OrganoId,
               r.materia AS Materia,
               s.quorum AS QuorumEntero,
               s.clase AS ClaseSesion
        FROM gob_resolucion_organo r
        JOIN gob_sesion s ON s.sesion_id = r.sesion_id
        WHERE r.resolucion_id = @resolucionId
        LIMIT 1;
        """;

    private const string SqlObtenerPorId = """
        SELECT d.dignatario_id AS DignatarioId,
               d.organo_id AS OrganoId,
               d.socio_id AS SocioId,
               d.cargo AS Cargo,
               d.calidad AS Calidad,
               d.posesion AS PosesionTexto,
               d.cese AS CeseTexto,
               d.motivo_cese AS MotivoCese,
               d.caucion AS CaucionCentavos,
               o.tipo AS TipoOrgano,
               o.es_unipersonal AS EsUnipersonalEntero,
               o.modalidad_asamblea AS ModalidadAsamblea
        FROM gob_dignatario d
        JOIN gob_organo o ON o.organo_id = d.organo_id
        WHERE d.dignatario_id = @dignatarioId
        LIMIT 1;
        """;

    private const string SqlExistePosesionDuplicada = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM gob_dignatario
            WHERE organo_id = @organoId
              AND socio_id = @socioId
              AND cargo = @cargo
              AND posesion = @fechaPosesion
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertar = """
        INSERT INTO gob_dignatario (
            dignatario_id, organo_id, socio_id, cargo, calidad, posesion, cese, motivo_cese, caucion
        ) VALUES (
            @dignatarioId, @organoId, @socioId, @cargo, @calidad, @posesion, @cese, @motivoCese, @caucion
        );
        """;

    private const string SqlActualizarCese = """
        UPDATE gob_dignatario
        SET cese = @cese,
            motivo_cese = @motivoCese
        WHERE dignatario_id = @dignatarioId;
        """;

    private const string SqlFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlListarFeriadosVigentes = """
        SELECT DISTINCT f.fecha
        FROM reg_feriado f
        WHERE f.fecha BETWEEN @desde AND @hasta
          AND f.vigente_desde <= f.fecha
          AND (f.vigente_hasta IS NULL OR f.vigente_hasta >= f.fecha)
        ORDER BY f.fecha;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public DignatarioRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<SocioEleccionInfo?> ObtenerSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSocio>(
            transaccion,
            SqlObtenerSocio,
            new { socioId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new SocioEleccionInfo(
                fila.SocioId,
                fila.PersonaId,
                fila.NumeroSocio,
                fila.Estado,
                fila.Identificacion,
                fila.NombreCompleto);
    }

    /// <inheritdoc />
    public async Task<PersonaDesignacionInfo?> ObtenerPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPersona>(
            transaccion,
            SqlObtenerPersona,
            new { personaId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new PersonaDesignacionInfo(fila.PersonaId, fila.Identificacion, fila.NombreCompleto);
    }

    /// <inheritdoc />
    public async Task<ResolucionEleccionInfo?> ObtenerResolucionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaResolucion>(
            transaccion,
            SqlObtenerResolucionPorId,
            new { resolucionId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new ResolucionEleccionInfo(
                fila.ResolucionId,
                fila.SesionId,
                fila.OrganoId,
                fila.Materia,
                fila.QuorumEntero == 1L,
                fila.ClaseSesion);
    }

    /// <inheritdoc />
    public async Task<Dignatario?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid dignatarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDignatario>(
            transaccion,
            SqlObtenerPorId,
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

        var posesion = DateOnly.ParseExact(fila.PosesionTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        DateOnly? cese = string.IsNullOrWhiteSpace(fila.CeseTexto)
            ? null
            : DateOnly.ParseExact(fila.CeseTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        Dinero? caucion = fila.CaucionCentavos is { } centavos
            ? Dinero.DeCentavos(centavos)
            : null;

        return Dignatario.Reconstruir(
            fila.DignatarioId,
            organo,
            fila.SocioId,
            fila.Cargo,
            fila.Calidad,
            posesion,
            cese,
            fila.MotivoCese,
            caucion);
    }

    /// <inheritdoc />
    public async Task<bool> ExistePosesionDuplicada(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        Guid socioId,
        string cargo,
        DateOnly fechaPosesion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExistePosesionDuplicada,
            new { organoId, socioId, cargo, fechaPosesion },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Dignatario dignatario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(dignatario);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    dignatarioId = dignatario.DignatarioId,
                    organoId = dignatario.Organo.OrganoId,
                    socioId = dignatario.SocioId,
                    cargo = dignatario.Cargo,
                    calidad = dignatario.Calidad,
                    posesion = dignatario.Posesion,
                    cese = dignatario.Cese?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    motivoCese = dignatario.MotivoCese,
                    caucion = dignatario.Caucion?.Centavos,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarCese(
        ITransaccionUnidadDeTrabajo transaccion,
        Dignatario dignatario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(dignatario);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCese,
                new
                {
                    dignatarioId = dignatario.DignatarioId,
                    cese = dignatario.Cese?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    motivoCese = dignatario.MotivoCese,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlFechaOperativaAbierta,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarEnTransaccion<DateOnly>(
            transaccion,
            SqlListarFeriadosVigentes,
            new { desde, hasta },
            ct).ConfigureAwait(false);
    }

    private sealed record FilaSocio(
        Guid SocioId,
        Guid PersonaId,
        string NumeroSocio,
        string Estado,
        string Identificacion,
        string NombreCompleto);

    private sealed record FilaPersona(
        Guid PersonaId,
        string Identificacion,
        string NombreCompleto);

    private sealed record FilaResolucion(
        Guid ResolucionId,
        Guid SesionId,
        Guid OrganoId,
        string Materia,
        long QuorumEntero,
        string ClaseSesion);

    private sealed class FilaDignatario
    {
        public Guid DignatarioId { get; init; }
        public Guid OrganoId { get; init; }
        public Guid SocioId { get; init; }
        public string Cargo { get; init; } = string.Empty;
        public string Calidad { get; init; } = string.Empty;
        public string PosesionTexto { get; init; } = string.Empty;
        public string? CeseTexto { get; init; }
        public string? MotivoCese { get; init; }
        public long? CaucionCentavos { get; init; }
        public string TipoOrgano { get; init; } = string.Empty;
        public long EsUnipersonalEntero { get; init; }
        public string ModalidadAsamblea { get; init; } = string.Empty;
    }
}
