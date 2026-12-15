using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Socios;

/// <summary>
/// Repositorio SQL directo con Dapper para el agregado <see cref="Socio"/> y lecturas asociadas de
/// cumplimiento, vínculo común y gobierno (<c>per_socio</c>, <c>per_verificacion_vinculo</c>,
/// <c>per_socio_estado_hist</c>).
/// </summary>
public sealed class SocioRepositorio : ISocioRepositorio
{
    private const string ColumnasSocio = """
        SELECT socio_id AS SocioId,
               persona_id AS PersonaId,
               numero_socio AS NumeroSocio,
               fecha_ingreso AS FechaIngreso,
               fecha_salida AS FechaSalidaTexto,
               motivo_salida AS MotivoSalida,
               estado AS EstadoTexto,
               es_fundador AS EsFundadorEntero
        FROM per_socio
        """;

    private const string SqlObtenerPorId = $"{ColumnasSocio}\r\nWHERE socio_id = @socioId\r\nLIMIT 1;";
    private const string SqlObtenerPorPersonaId = $"{ColumnasSocio}\r\nWHERE persona_id = @personaId\r\nLIMIT 1;";

    private const string SqlListarVerificaciones = """
        SELECT verificacion_vinculo_id AS VerificacionVinculoId,
               socio_id AS SocioId,
               vinculo_id AS VinculoId,
               evidencia AS Evidencia,
               archivo_id AS ArchivoIdTexto,
               solicitud_archivo_id AS SolicitudArchivoIdTexto,
               certificado_por AS CertificadoPorTexto,
               certificado_por_usuario_id AS CertificadoPorUsuarioIdTexto,
               fecha AS Fecha,
               proxima_revision AS ProximaRevision
        FROM per_verificacion_vinculo
        WHERE socio_id = @socioId
        ORDER BY fecha ASC, verificacion_vinculo_id ASC;
        """;

    private const string SqlListarHistorial = """
        SELECT hist_id AS HistId,
               socio_id AS SocioId,
               estado_anterior AS EstadoAnteriorTexto,
               estado_nuevo AS EstadoNuevoTexto,
               causa AS CausaTexto,
               fecha_solicitud AS FechaSolicitud,
               fecha_efecto AS FechaEfecto,
               resolucion_id AS ResolucionIdTexto,
               archivo_id AS ArchivoIdTexto,
               autorizacion_id AS AutorizacionIdTexto
        FROM per_socio_estado_hist
        WHERE socio_id = @socioId
        ORDER BY fecha_efecto ASC, hist_id ASC;
        """;

    private const string SqlObtenerFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlMaxRowIdSocio = "SELECT COALESCE(MAX(rowid), 0) + 1 FROM per_socio;";

    private const string SqlExisteNumeroSocio = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM per_socio
            WHERE numero_socio = @numeroSocio
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlPoliticaRetencionExiste = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM aud_politica_retencion
            WHERE politica_retencion_id = @politicaRetencionId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlObtenerInstitucion = """
        SELECT institucion_id AS InstitucionId,
               tipo_entidad AS TipoEntidadTexto
        FROM reg_institucion
        ORDER BY rowid ASC
        LIMIT 1;
        """;

    private const string SqlObtenerVinculoPorId = """
        SELECT vinculo_id AS VinculoId,
               institucion_id AS InstitucionId,
               tipo AS TipoTexto,
               entidad_referencia AS EntidadReferencia,
               documento_legal AS DocumentoLegal,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHastaTexto
        FROM reg_vinculo_comun
        WHERE institucion_id = @institucionId
          AND vinculo_id = @vinculoId
        LIMIT 1;
        """;

    private const string SqlObtenerVinculoVigenteEnFecha = """
        SELECT vinculo_id AS VinculoId,
               institucion_id AS InstitucionId,
               tipo AS TipoTexto,
               entidad_referencia AS EntidadReferencia,
               documento_legal AS DocumentoLegal,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHastaTexto
        FROM reg_vinculo_comun
        WHERE institucion_id = @institucionId
          AND vigente_desde <= @fechaOperativa
          AND (vigente_hasta IS NULL OR vigente_hasta >= @fechaOperativa)
        ORDER BY vigente_desde DESC, rowid DESC
        LIMIT 1;
        """;

    private const string SqlConsultarUltimasListas = """
        WITH ultimas AS (
            SELECT coincidencia,
                   ROW_NUMBER() OVER (
                       PARTITION BY COALESCE(lista_id, consulta_lista_id)
                       ORDER BY fecha_consulta DESC, rowid DESC
                   ) AS rn
            FROM pla_consulta_lista
            WHERE persona_id = @personaId
        )
        SELECT COUNT(*) AS TotalConsultas,
               COALESCE(SUM(CASE WHEN coincidencia = 1 THEN 1 ELSE 0 END), 0) AS Coincidencias
        FROM ultimas
        WHERE rn = 1;
        """;

    private const string SqlUltimaDiligenciaSocio = """
        SELECT dd.resultado AS Resultado,
               dd.bloquea_operaciones AS BloqueaOperaciones
        FROM pla_debida_diligencia dd
        JOIN pla_contraparte c ON c.contraparte_id = dd.contraparte_id
        WHERE c.persona_id = @personaId
          AND c.tipo_rol = 'SOCIO'
          AND c.hasta IS NULL
        ORDER BY dd.fecha DESC, dd.rowid DESC
        LIMIT 1;
        """;

    private const string SqlObtenerDignatarioPorId = """
        SELECT dignatario_id AS DignatarioId,
               posesion AS Posesion,
               cese AS CeseTexto
        FROM gob_dignatario
        WHERE dignatario_id = @dignatarioId
        LIMIT 1;
        """;

    private const string SqlResolverDignatarioVigente = """
        SELECT d.dignatario_id AS DignatarioId,
               d.posesion AS Posesion,
               d.cese AS CeseTexto
        FROM gob_dignatario d
        JOIN gob_organo o ON o.organo_id = d.organo_id
        JOIN per_socio s ON s.socio_id = d.socio_id
        WHERE d.cese IS NULL
          AND d.posesion <= @fechaOperativa
          AND s.estado = 'ACTIVO'
        ORDER BY
            CASE WHEN s.persona_id = (SELECT persona_id FROM aud_usuario WHERE usuario_id = @actorUsuarioId LIMIT 1) THEN 0 ELSE 1 END ASC,
            CASE WHEN o.tipo = 'DIRECTIVO' THEN 0 ELSE 1 END ASC,
            CASE d.cargo
                WHEN 'SECRETARIO' THEN 0
                WHEN 'PRESIDENTE' THEN 1
                WHEN 'REPRESENTANTE_LEGAL' THEN 2
                WHEN 'VICEPRESIDENTE' THEN 3
                ELSE 4
            END ASC,
            d.posesion DESC,
            d.rowid ASC
        LIMIT 1;
        """;

    private const string SqlObtenerResolucion = """
        SELECT r.resolucion_id AS ResolucionId,
               o.tipo AS TipoOrgano,
               s.quorum AS QuorumEntero
        FROM gob_resolucion_organo r
        JOIN gob_sesion s ON s.sesion_id = r.sesion_id
        JOIN gob_organo o ON o.organo_id = s.organo_id
        WHERE r.resolucion_id = @resolucionId
        LIMIT 1;
        """;

    private const string SqlInsertarSocio = """
        INSERT INTO per_socio (
            socio_id, persona_id, numero_socio, fecha_ingreso, fecha_salida, motivo_salida, estado, es_fundador, autorizacion_id
        ) VALUES (
            @socioId, @personaId, @numeroSocio, @fechaIngreso, @fechaSalida, @motivoSalida, @estado, @esFundador, @autorizacionId
        );
        """;

    private const string SqlInsertarVerificacionVinculo = """
        INSERT INTO per_verificacion_vinculo (
            verificacion_vinculo_id, socio_id, vinculo_id, evidencia, archivo_id, solicitud_archivo_id, certificado_por, certificado_por_usuario_id, fecha, proxima_revision
        ) VALUES (
            @verificacionVinculoId, @socioId, @vinculoId, @evidencia, @archivoId, @solicitudArchivoId, @certificadoPor, @certificadoPorUsuarioId, @fecha, @proximaRevision
        );
        """;

    private const string SqlInsertarHistorialEstado = """
        INSERT INTO per_socio_estado_hist (
            hist_id, socio_id, estado_anterior, estado_nuevo, causa, fecha_solicitud, fecha_efecto, resolucion_id, autorizacion_id, archivo_id
        ) VALUES (
            @histId, @socioId, @estadoAnterior, @estadoNuevo, @causa, @fechaSolicitud, @fechaEfecto, @resolucionId, @autorizacionId, @archivoId
        );
        """;

    private const string SqlActualizarEstadoBajaSocio = """
        UPDATE per_socio
        SET estado = @estado,
            fecha_salida = @fechaSalida,
            motivo_salida = @motivoSalida
        WHERE socio_id = @socioId;
        """;

    private const string SqlEsDignatarioEnFunciones = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM gob_dignatario
            WHERE socio_id = @socioId
              AND cese IS NULL
              AND posesion <= @fechaOperativa
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlContarCreditosGarantizadosVigentes = """
        SELECT COUNT(DISTINCT gc.credito_id)
        FROM cre_garante_credito gc
        JOIN cre_credito c ON c.credito_id = gc.credito_id
        WHERE gc.socio_garante_id = @socioId
          AND c.estado IN ('CONCEDIDO', 'VIGENTE');
        """;

    private const string SqlObtenerReglaSocioGarante = """
        SELECT regla_socio_garante
        FROM reg_institucion
        ORDER BY rowid ASC
        LIMIT 1;
        """;

    private const string SqlContarSociosActivos = """
        SELECT COUNT(*)
        FROM per_socio
        WHERE estado = 'ACTIVO';
        """;

    private const string SqlArchivoDigitalExiste = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cmp_archivo_digital
            WHERE archivo_id = @archivoId
        ) THEN 1 ELSE 0 END;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SocioRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Socio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSocio>(
            transaccion,
            SqlObtenerPorId,
            new { socioId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Socio?> ObtenerPorPersonaId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSocio>(
            transaccion,
            SqlObtenerPorPersonaId,
            new { personaId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await CargarDetalleAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlObtenerFechaOperativaAbierta,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<long> CalcularSiguienteCorrelativo(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var correlativo = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlMaxRowIdSocio,
            parametros: null,
            ct).ConfigureAwait(false);

        if (correlativo < 1)
        {
            correlativo = 1;
        }

        while (true)
        {
            var numero = Socio.FormatearNumeroSocio(correlativo);
            var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
                transaccion,
                SqlExisteNumeroSocio,
                new { numeroSocio = numero.Valor },
                ct).ConfigureAwait(false);

            if (existe == 0L)
            {
                return correlativo;
            }

            correlativo++;
        }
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
    public async Task<ContextoVinculoAdmision> ObtenerContextoVinculoAdmision(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        Guid? vinculoIdSolicitado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var institucion = await ConsultaSql.ConsultarUnoEnTransaccion<FilaInstitucion>(
            transaccion,
            SqlObtenerInstitucion,
            parametros: null,
            ct).ConfigureAwait(false);

        if (institucion is null)
        {
            return new ContextoVinculoAdmision(false, null, null);
        }

        var tipoEntidad = Institucion.ParsearTipoEntidad(institucion.TipoEntidadTexto);
        if (tipoEntidad.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de entidad no reconocido en reg_institucion: {institucion.TipoEntidadTexto}");
        }

        var filaVinculo = vinculoIdSolicitado is { } vinculoId
            ? await ConsultaSql.ConsultarUnoEnTransaccion<FilaVinculoComun>(
                transaccion,
                SqlObtenerVinculoPorId,
                new { institucionId = institucion.InstitucionId, vinculoId },
                ct).ConfigureAwait(false)
            : await ConsultaSql.ConsultarUnoEnTransaccion<FilaVinculoComun>(
                transaccion,
                SqlObtenerVinculoVigenteEnFecha,
                new { institucionId = institucion.InstitucionId, fechaOperativa },
                ct).ConfigureAwait(false);

        if (filaVinculo is null)
        {
            return new ContextoVinculoAdmision(true, tipoEntidad.Valor, null);
        }

        var tipoVinculo = VinculoComun.ParsearTipo(filaVinculo.TipoTexto);
        if (tipoVinculo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de vínculo común no reconocido en reg_vinculo_comun: {filaVinculo.TipoTexto}");
        }

        DateOnly? vigenteHasta = string.IsNullOrWhiteSpace(filaVinculo.VigenteHastaTexto)
            ? null
            : DateOnly.ParseExact(filaVinculo.VigenteHastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var vinculo = VinculoComun.Reconstruir(
            filaVinculo.VinculoId,
            filaVinculo.InstitucionId,
            tipoVinculo.Valor,
            filaVinculo.EntidadReferencia,
            filaVinculo.DocumentoLegal,
            filaVinculo.VigenteDesde,
            vigenteHasta);

        return new ContextoVinculoAdmision(true, tipoEntidad.Valor, vinculo);
    }

    /// <inheritdoc />
    public async Task<EstadoCumplimientoPersona> ObtenerEstadoCumplimientoPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var resumenListas = await ConsultaSql.ConsultarUnoEnTransaccion<FilaResumenListas>(
            transaccion,
            SqlConsultarUltimasListas,
            new { personaId },
            ct).ConfigureAwait(false);

        var tieneConsultas = resumenListas is not null && resumenListas.TotalConsultas > 0;
        var tieneCoincidencia = resumenListas is not null && resumenListas.Coincidencias > 0;

        var diligencia = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDiligencia>(
            transaccion,
            SqlUltimaDiligenciaSocio,
            new { personaId },
            ct).ConfigureAwait(false);

        var diligenciaConforme = diligencia is not null
            && string.Equals(diligencia.Resultado, "CONFORME", StringComparison.Ordinal)
            && diligencia.BloqueaOperaciones == 0L;

        return new EstadoCumplimientoPersona(tieneConsultas, tieneCoincidencia, diligenciaConforme);
    }

    /// <inheritdoc />
    public async Task<ContextoDignatarioCertificador?> ObtenerDignatarioCertificador(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? dignatarioIdSolicitado,
        Guid actorUsuarioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = dignatarioIdSolicitado is { } idSolicitado
            ? await ConsultaSql.ConsultarUnoEnTransaccion<FilaDignatario>(
                transaccion,
                SqlObtenerDignatarioPorId,
                new { dignatarioId = idSolicitado },
                ct).ConfigureAwait(false)
            : await ConsultaSql.ConsultarUnoEnTransaccion<FilaDignatario>(
                transaccion,
                SqlResolverDignatarioVigente,
                new { actorUsuarioId, fechaOperativa },
                ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        DateOnly? cese = string.IsNullOrWhiteSpace(fila.CeseTexto)
            ? null
            : DateOnly.ParseExact(fila.CeseTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var enFunciones = cese is null && fila.Posesion <= fechaOperativa;
        return new ContextoDignatarioCertificador(fila.DignatarioId, enFunciones);
    }

    /// <inheritdoc />
    public async Task<ContextoResolucionAdmision?> ObtenerResolucionAdmision(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaResolucion>(
            transaccion,
            SqlObtenerResolucion,
            new { resolucionId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new ContextoResolucionAdmision(fila.ResolucionId, fila.TipoOrgano, fila.QuorumEntero == 1L);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Socio socio,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(socio);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSocio,
                new
                {
                    socioId = socio.SocioId,
                    personaId = socio.PersonaId,
                    numeroSocio = socio.NumeroSocio,
                    fechaIngreso = socio.FechaIngreso,
                    fechaSalida = socio.FechaSalida?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    motivoSalida = socio.MotivoSalida,
                    estado = socio.EstadoComoTexto(),
                    esFundador = socio.EsFundador ? 1L : 0L,
                    autorizacionId = socio.AutorizacionId?.ToString("D", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        foreach (var v in socio.VerificacionVinculos)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarVerificacionVinculo,
                    new
                    {
                        verificacionVinculoId = v.VerificacionVinculoId,
                        socioId = v.SocioId,
                        vinculoId = v.VinculoId,
                        evidencia = v.Evidencia,
                        archivoId = v.ArchivoId?.ToString("D", CultureInfo.InvariantCulture),
                        solicitudArchivoId = v.SolicitudArchivoId?.ToString("D", CultureInfo.InvariantCulture),
                        certificadoPor = v.CertificadoPor?.ToString("D", CultureInfo.InvariantCulture),
                        certificadoPorUsuarioId = v.CertificadoPorUsuarioId?.ToString("D", CultureInfo.InvariantCulture),
                        fecha = v.Fecha,
                        proximaRevision = v.ProximaRevision,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        foreach (var h in socio.HistorialEstados)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarHistorialEstado,
                    new
                    {
                        histId = h.HistId,
                        socioId = h.SocioId,
                        estadoAnterior = Socio.EstadoComoTexto(h.EstadoAnterior),
                        estadoNuevo = Socio.EstadoComoTexto(h.EstadoNuevo),
                        causa = Socio.CausaComoTexto(h.Causa),
                        fechaSolicitud = h.FechaSolicitud,
                        fechaEfecto = h.FechaEfecto,
                        resolucionId = h.ResolucionId?.ToString("D", CultureInfo.InvariantCulture),
                        autorizacionId = h.AutorizacionId?.ToString("D", CultureInfo.InvariantCulture),
                        archivoId = h.ArchivoRespaldoId?.ToString("D", CultureInfo.InvariantCulture),
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<ContextoBajaSocio> ObtenerContextoBajaSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var esDignatario = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlEsDignatarioEnFunciones,
            new { socioId, fechaOperativa },
            ct).ConfigureAwait(false);

        var creditosGarantizados = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlContarCreditosGarantizadosVigentes,
            new { socioId },
            ct).ConfigureAwait(false);

        var reglaTexto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlObtenerReglaSocioGarante,
            parametros: null,
            ct).ConfigureAwait(false);

        var regla = ReglaSocioGarante.RechazarBaja;
        if (!string.IsNullOrWhiteSpace(reglaTexto))
        {
            var parseada = Institucion.ParsearReglaSocioGarante(reglaTexto);
            if (parseada.EsFallo)
            {
                throw new InvalidOperationException($"Regla de socio garante no reconocida en reg_institucion: {reglaTexto}");
            }

            regla = parseada.Valor;
        }

        return new ContextoBajaSocio(
            esDignatario == 1L,
            checked((int)creditosGarantizados),
            regla);
    }

    /// <inheritdoc />
    public async Task<int> ContarSociosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var total = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlContarSociosActivos,
            parametros: null,
            ct).ConfigureAwait(false);

        return checked((int)total);
    }

    /// <inheritdoc />
    public async Task<bool> ArchivoDigitalExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlArchivoDigitalExiste,
            new { archivoId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public async Task RegistrarBaja(
        ITransaccionUnidadDeTrabajo transaccion,
        Socio socio,
        HistorialEstadoSocio historialBaja,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(socio);
        ArgumentNullException.ThrowIfNull(historialBaja);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstadoBajaSocio,
                new
                {
                    socioId = socio.SocioId,
                    estado = socio.EstadoComoTexto(),
                    fechaSalida = socio.FechaSalida?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    motivoSalida = socio.MotivoSalida,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarHistorialEstado,
                new
                {
                    histId = historialBaja.HistId,
                    socioId = historialBaja.SocioId,
                    estadoAnterior = Socio.EstadoComoTexto(historialBaja.EstadoAnterior),
                    estadoNuevo = Socio.EstadoComoTexto(historialBaja.EstadoNuevo),
                    causa = Socio.CausaComoTexto(historialBaja.Causa),
                    fechaSolicitud = historialBaja.FechaSolicitud,
                    fechaEfecto = historialBaja.FechaEfecto,
                    resolucionId = historialBaja.ResolucionId?.ToString("D", CultureInfo.InvariantCulture),
                    autorizacionId = historialBaja.AutorizacionId?.ToString("D", CultureInfo.InvariantCulture),
                    archivoId = historialBaja.ArchivoRespaldoId?.ToString("D", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static async Task<Socio> CargarDetalleAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        FilaSocio fila,
        CancellationToken ct)
    {
        var estado = Socio.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en per_socio: {fila.EstadoTexto}");
        }

        DateOnly? fechaSalida = string.IsNullOrWhiteSpace(fila.FechaSalidaTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaSalidaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var filasVerif = await ConsultaSql.ConsultarEnTransaccion<FilaVerificacion>(
            transaccion,
            SqlListarVerificaciones,
            new { socioId = fila.SocioId },
            ct).ConfigureAwait(false);

        var filasHist = await ConsultaSql.ConsultarEnTransaccion<FilaHistorial>(
            transaccion,
            SqlListarHistorial,
            new { socioId = fila.SocioId },
            ct).ConfigureAwait(false);

        var verificaciones = filasVerif.Select(v => VerificacionVinculo.Reconstruir(
            v.VerificacionVinculoId,
            v.SocioId,
            v.VinculoId,
            v.Evidencia,
            string.IsNullOrWhiteSpace(v.ArchivoIdTexto) ? null : Guid.ParseExact(v.ArchivoIdTexto, "D"),
            string.IsNullOrWhiteSpace(v.CertificadoPorTexto) ? null : Guid.ParseExact(v.CertificadoPorTexto, "D"),
            v.Fecha,
            v.ProximaRevision,
            string.IsNullOrWhiteSpace(v.CertificadoPorUsuarioIdTexto) ? null : Guid.ParseExact(v.CertificadoPorUsuarioIdTexto, "D"),
            string.IsNullOrWhiteSpace(v.SolicitudArchivoIdTexto) ? null : Guid.ParseExact(v.SolicitudArchivoIdTexto, "D")));

        var historial = filasHist.Select(h =>
        {
            var estAnt = Socio.ParsearEstado(h.EstadoAnteriorTexto);
            var estNvo = Socio.ParsearEstado(h.EstadoNuevoTexto);
            var causa = Socio.ParsearCausa(h.CausaTexto);
            if (estAnt.EsFallo || estNvo.EsFallo || causa.EsFallo)
            {
                throw new InvalidOperationException("Registro inválido en per_socio_estado_hist.");
            }

            return HistorialEstadoSocio.Reconstruir(
                h.HistId,
                h.SocioId,
                estAnt.Valor,
                estNvo.Valor,
                causa.Valor,
                h.FechaSolicitud,
                h.FechaEfecto,
                string.IsNullOrWhiteSpace(h.ResolucionIdTexto) ? null : Guid.ParseExact(h.ResolucionIdTexto, "D"),
                string.IsNullOrWhiteSpace(h.ArchivoIdTexto) ? null : Guid.ParseExact(h.ArchivoIdTexto, "D"),
                string.IsNullOrWhiteSpace(h.AutorizacionIdTexto) ? null : Guid.ParseExact(h.AutorizacionIdTexto, "D"));
        });

        return Socio.Reconstruir(
            fila.SocioId,
            fila.PersonaId,
            fila.NumeroSocio,
            fila.FechaIngreso,
            fechaSalida,
            fila.MotivoSalida,
            estado.Valor,
            fila.EsFundadorEntero != 0L,
            verificaciones,
            historial);
    }

    private sealed record FilaSocio(
        Guid SocioId,
        Guid PersonaId,
        string NumeroSocio,
        DateOnly FechaIngreso,
        string? FechaSalidaTexto,
        string? MotivoSalida,
        string EstadoTexto,
        long EsFundadorEntero);

    private sealed record FilaVerificacion(
        Guid VerificacionVinculoId,
        Guid SocioId,
        Guid VinculoId,
        string Evidencia,
        string? ArchivoIdTexto,
        string? SolicitudArchivoIdTexto,
        string? CertificadoPorTexto,
        string? CertificadoPorUsuarioIdTexto,
        DateOnly Fecha,
        DateOnly ProximaRevision);

    private sealed record FilaHistorial(
        Guid HistId,
        Guid SocioId,
        string EstadoAnteriorTexto,
        string EstadoNuevoTexto,
        string CausaTexto,
        DateOnly FechaSolicitud,
        DateOnly FechaEfecto,
        string? ResolucionIdTexto,
        string? ArchivoIdTexto,
        string? AutorizacionIdTexto);

    private sealed record FilaInstitucion(Guid InstitucionId, string TipoEntidadTexto);

    private sealed record FilaVinculoComun(
        Guid VinculoId,
        Guid InstitucionId,
        string TipoTexto,
        string? EntidadReferencia,
        string DocumentoLegal,
        DateOnly VigenteDesde,
        string? VigenteHastaTexto);

    private sealed record FilaResumenListas(long TotalConsultas, long Coincidencias);

    private sealed record FilaDiligencia(string? Resultado, long BloqueaOperaciones);

    private sealed record FilaDignatario(Guid DignatarioId, DateOnly Posesion, string? CeseTexto);

    private sealed record FilaResolucion(Guid ResolucionId, string TipoOrgano, long QuorumEntero);
}
