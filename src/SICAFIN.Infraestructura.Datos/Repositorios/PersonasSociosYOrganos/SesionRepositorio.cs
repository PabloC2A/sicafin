using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="Sesion"/> y <see cref="ResolucionOrgano"/>
/// (<c>gob_organo</c>, <c>gob_sesion</c>, <c>gob_resolucion_organo</c>; <c>SCRUM-43</c>, <c>ADR-035</c>).
/// </summary>
public sealed class SesionRepositorio : ISesionRepositorio
{
    private const string FuentePadronSociosActivos = "PADRON_SOCIOS_ACTIVOS";
    private const string FuentePadronRepresentantesAsamblea = "PADRON_REPRESENTANTES_ASAMBLEA";
    private const string FuentePadronDignatariosOrgano = "PADRON_DIGNATARIOS_ORGANO";

    private const string SqlObtenerOrganoPorId = """
        SELECT organo_id AS OrganoId,
               tipo AS Tipo,
               es_unipersonal AS EsUnipersonalEntero,
               modalidad_asamblea AS ModalidadAsamblea
        FROM gob_organo
        WHERE organo_id = @organoId
        LIMIT 1;
        """;

    private const string SqlPadronSociosActivos = """
        SELECT socio_id
        FROM per_socio
        WHERE estado = 'ACTIVO'
          AND fecha_ingreso <= @fechaSesion
          AND (fecha_salida IS NULL OR fecha_salida > @fechaSesion)
        ORDER BY socio_id ASC;
        """;

    private const string SqlPadronRepresentantesAsamblea = """
        SELECT DISTINCT d.socio_id
        FROM gob_dignatario d
        JOIN per_socio s ON s.socio_id = d.socio_id
        WHERE d.organo_id = @organoId
          AND d.cargo = 'REPRESENTANTE_ASAMBLEA'
          AND d.calidad = 'PRINCIPAL'
          AND d.posesion <= @fechaSesion
          AND (d.cese IS NULL OR d.cese > @fechaSesion)
          AND s.estado = 'ACTIVO'
          AND s.fecha_ingreso <= @fechaSesion
          AND (s.fecha_salida IS NULL OR s.fecha_salida > @fechaSesion)
        ORDER BY d.socio_id ASC;
        """;

    private const string SqlPadronDignatariosOrgano = """
        SELECT DISTINCT d.socio_id
        FROM gob_dignatario d
        JOIN per_socio s ON s.socio_id = d.socio_id
        WHERE d.organo_id = @organoId
          AND d.calidad = 'PRINCIPAL'
          AND d.posesion <= @fechaSesion
          AND (d.cese IS NULL OR d.cese > @fechaSesion)
          AND s.estado = 'ACTIVO'
          AND s.fecha_ingreso <= @fechaSesion
          AND (s.fecha_salida IS NULL OR s.fecha_salida > @fechaSesion)
        ORDER BY d.socio_id ASC;
        """;

    private const string SqlObtenerSesionPorId = """
        SELECT s.sesion_id AS SesionId,
               s.organo_id AS OrganoId,
               o.es_unipersonal AS OrganoEsUnipersonalEntero,
               s.clase AS ClaseTexto,
               s.modalidad AS ModalidadTexto,
               s.inicio AS InicioTexto,
               s.fin AS FinTexto,
               s.socios_habilitados AS SociosHabilitados,
               s.presentes AS Presentes,
               s.quorum AS QuorumEntero,
               s.convocatoria_numero AS ConvocatoriaNumero
        FROM gob_sesion s
        JOIN gob_organo o ON o.organo_id = s.organo_id
        WHERE s.sesion_id = @sesionId
        LIMIT 1;
        """;

    private const string SqlInsertarSesion = """
        INSERT INTO gob_sesion (
            sesion_id, organo_id, clase, modalidad, inicio, fin,
            socios_habilitados, presentes, quorum, convocatoria_numero
        ) VALUES (
            @sesionId, @organoId, @clase, @modalidad, @inicioUtc, @finUtc,
            @sociosHabilitados, @presentes, @quorum, @convocatoriaNumero
        );
        """;

    private const string SqlExisteNumeroResolucion = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM gob_resolucion_organo
            WHERE sesion_id = @sesionId
              AND UPPER(TRIM(numero)) = UPPER(TRIM(@numero))
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertarResolucion = """
        INSERT INTO gob_resolucion_organo (
            resolucion_id, sesion_id, numero, materia, texto,
            votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id
        ) VALUES (
            @resolucionId, @sesionId, @numero, @materia, @texto,
            @votosFavor, @votosContra, @abstenciones, @votoSecreto, @archivoId
        );
        """;

    private const string SqlExistePoliticaRetencion = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aud_politica_retencion
            WHERE politica_retencion_id = @politicaRetencionId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlAutorizacionActorEnFecha = """
        SELECT CASE WHEN u.estado = 'ACTIVO' AND u.fecha_baja IS NULL THEN 1 ELSE 0 END AS UsuarioActivo,
               CASE WHEN LOWER(TRIM(u.nombre_usuario)) = 'sistema' THEN 1 ELSE 0 END AS EsSistema,
               CASE WHEN EXISTS (
                   SELECT 1
                   FROM aud_usuario_rol ur
                   JOIN aud_rol r ON r.rol_id = ur.rol_id
                   WHERE ur.usuario_id = u.usuario_id
                     AND r.nombre = 'SECRETARIO'
                     AND @fecha BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
               ) THEN 1 ELSE 0 END AS EsSecretario,
               CASE WHEN EXISTS (
                   SELECT 1
                   FROM aud_usuario_rol ur
                   JOIN aud_rol r ON r.rol_id = ur.rol_id
                   WHERE ur.usuario_id = u.usuario_id
                     AND r.nombre = 'AUDITOR'
                     AND @fecha BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
               ) THEN 1 ELSE 0 END AS EsAuditor,
               CASE WHEN EXISTS (
                   SELECT 1
                   FROM aud_usuario_rol ur
                   JOIN aud_rol_permiso rp ON rp.rol_id = ur.rol_id
                   WHERE ur.usuario_id = u.usuario_id
                     AND rp.permiso = @permiso
                     AND @fecha BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
               ) THEN 1 ELSE 0 END AS TienePermiso
        FROM aud_usuario u
        WHERE u.usuario_id = @actorId
        LIMIT 1;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SesionRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<OrganoGobiernoDto?> ObtenerOrganoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOrgano>(
            transaccion,
            SqlObtenerOrganoPorId,
            new { organoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new OrganoGobiernoDto(
                Guid.ParseExact(fila.OrganoId, "D"),
                fila.Tipo,
                fila.EsUnipersonalEntero == 1,
                fila.ModalidadAsamblea);
    }

    /// <inheritdoc />
    public async Task<PadronOrganoDto> ObtenerPadronHabilitadoEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        OrganoGobiernoDto organo,
        DateOnly fechaSesion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(organo);

        var fechaTexto = fechaSesion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var tipo = organo.Tipo.Trim().ToUpperInvariant();
        var modalidad = organo.ModalidadAsamblea?.Trim().ToUpperInvariant();

        string fuente;
        IReadOnlyList<string> filas;
        if (string.Equals(tipo, "GOBIERNO", StringComparison.Ordinal))
        {
            if (string.Equals(modalidad, "REPRESENTANTES", StringComparison.Ordinal))
            {
                fuente = FuentePadronRepresentantesAsamblea;
                filas = await ConsultaSql.ConsultarEnTransaccion<string>(
                    transaccion,
                    SqlPadronRepresentantesAsamblea,
                    new { organoId = organo.OrganoId, fechaSesion = fechaTexto },
                    ct).ConfigureAwait(false);
            }
            else
            {
                fuente = FuentePadronSociosActivos;
                filas = await ConsultaSql.ConsultarEnTransaccion<string>(
                    transaccion,
                    SqlPadronSociosActivos,
                    new { fechaSesion = fechaTexto },
                    ct).ConfigureAwait(false);
            }
        }
        else
        {
            fuente = FuentePadronDignatariosOrgano;
            filas = await ConsultaSql.ConsultarEnTransaccion<string>(
                transaccion,
                SqlPadronDignatariosOrgano,
                new { organoId = organo.OrganoId, fechaSesion = fechaTexto },
                ct).ConfigureAwait(false);
        }

        var ids = filas
            .Select(static id => Guid.ParseExact(id, "D"))
            .ToArray();

        return new PadronOrganoDto(fuente, ids);
    }

    /// <inheritdoc />
    public async Task<Sesion?> ObtenerSesionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSesion>(
            transaccion,
            SqlObtenerSesionPorId,
            new { sesionId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var clase = Sesion.ParsearClase(fila.ClaseTexto);
        var modalidad = Sesion.ParsearModalidad(fila.ModalidadTexto);
        if (clase.EsFallo || modalidad.EsFallo)
        {
            throw new InvalidOperationException("Los valores almacenados de la sesión no son válidos.");
        }

        var inicioUtc = DateTimeOffset.Parse(
            fila.InicioTexto,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        DateTimeOffset? finUtc = string.IsNullOrWhiteSpace(fila.FinTexto)
            ? null
            : DateTimeOffset.Parse(
                fila.FinTexto,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

        return Sesion.Reconstruir(
            Guid.ParseExact(fila.SesionId, "D"),
            Guid.ParseExact(fila.OrganoId, "D"),
            clase.Valor,
            modalidad.Valor,
            inicioUtc,
            finUtc,
            checked((int)fila.SociosHabilitados),
            checked((int)fila.Presentes),
            fila.QuorumEntero == 1,
            checked((int)fila.ConvocatoriaNumero),
            fila.OrganoEsUnipersonalEntero == 1);
    }

    /// <inheritdoc />
    public Task InsertarSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Sesion sesion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(sesion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSesion,
                new
                {
                    sesionId = sesion.SesionId,
                    organoId = sesion.OrganoId,
                    clase = sesion.ClaseComoTexto(),
                    modalidad = sesion.ModalidadComoTexto(),
                    inicioUtc = sesion.InicioUtc,
                    finUtc = sesion.FinUtc,
                    sociosHabilitados = sesion.SociosHabilitados,
                    presentes = sesion.Presentes,
                    quorum = sesion.Quorum ? 1 : 0,
                    convocatoriaNumero = sesion.ConvocatoriaNumero,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> ExisteNumeroResolucionEnSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        string numero,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteNumeroResolucion,
            new { sesionId, numero },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public Task InsertarResolucion(
        ITransaccionUnidadDeTrabajo transaccion,
        ResolucionOrgano resolucion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(resolucion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarResolucion,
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
                    archivoId = resolucion.ArchivoId,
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

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExistePoliticaRetencion,
            new { politicaRetencionId },
            ct).ConfigureAwait(false);

        return existe == 1L;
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
    public async Task<AutorizacionGobiernoDto?> ObtenerAutorizacionActorEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid actorId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaAutorizacion>(
            transaccion,
            SqlAutorizacionActorEnFecha,
            new
            {
                actorId,
                fecha = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                permiso = ServicioRegistrarSesionYResoluciones.PermisoRegistrarSesionYResoluciones,
            },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new AutorizacionGobiernoDto(
                fila.UsuarioActivo == 1L,
                fila.EsSistema == 1L,
                fila.EsSecretario == 1L,
                fila.EsAuditor == 1L,
                fila.TienePermiso == 1L);
    }

    private sealed class FilaOrgano
    {
        public string OrganoId { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public long EsUnipersonalEntero { get; init; }
        public string? ModalidadAsamblea { get; init; }
    }

    private sealed class FilaSesion
    {
        public string SesionId { get; init; } = string.Empty;
        public string OrganoId { get; init; } = string.Empty;
        public long OrganoEsUnipersonalEntero { get; init; }
        public string ClaseTexto { get; init; } = string.Empty;
        public string ModalidadTexto { get; init; } = string.Empty;
        public string InicioTexto { get; init; } = string.Empty;
        public string? FinTexto { get; init; }
        public long SociosHabilitados { get; init; }
        public long Presentes { get; init; }
        public long QuorumEntero { get; init; }
        public long ConvocatoriaNumero { get; init; }
    }

    private sealed class FilaAutorizacion
    {
        public long UsuarioActivo { get; init; }
        public long EsSistema { get; init; }
        public long EsSecretario { get; init; }
        public long EsAuditor { get; init; }
        public long TienePermiso { get; init; }
    }
}
