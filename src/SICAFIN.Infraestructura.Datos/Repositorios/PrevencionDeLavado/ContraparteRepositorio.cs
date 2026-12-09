using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper del agregado <see cref="Contraparte"/> y las tablas de
/// debida diligencia (<c>SCRUM-44</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ContraparteRepositorio : IContraparteRepositorio
{
    private const string SqlObtenerPersona = """
        SELECT persona_id AS PersonaId,
               es_pep AS EsPep
        FROM per_persona
        WHERE persona_id = @personaId
        LIMIT 1;
        """;

    private const string SqlObtenerPorPersonaYRol = """
        SELECT contraparte_id AS ContraparteId,
               persona_id AS PersonaId,
               tipo_rol AS TipoRol,
               nivel_riesgo_actual AS NivelRiesgoActual,
               frecuencia_actualizacion_meses AS FrecuenciaActualizacionMeses,
               ultima_actualizacion AS UltimaActualizacion,
               desde AS Desde,
               hasta AS HastaTexto
        FROM pla_contraparte
        WHERE persona_id = @personaId
          AND tipo_rol = @tipoRol
          AND hasta IS NULL
        ORDER BY desde DESC, contraparte_id DESC
        LIMIT 1;
        """;

    private const string SqlObtenerPorId = """
        SELECT contraparte_id AS ContraparteId,
               persona_id AS PersonaId,
               tipo_rol AS TipoRol,
               nivel_riesgo_actual AS NivelRiesgoActual,
               frecuencia_actualizacion_meses AS FrecuenciaActualizacionMeses,
               ultima_actualizacion AS UltimaActualizacion,
               desde AS Desde,
               hasta AS HastaTexto
        FROM pla_contraparte
        WHERE contraparte_id = @contraparteId
        LIMIT 1;
        """;

    private const string SqlInsertarContraparte = """
        INSERT INTO pla_contraparte (
            contraparte_id,
            persona_id,
            tipo_rol,
            nivel_riesgo_actual,
            frecuencia_actualizacion_meses,
            ultima_actualizacion,
            desde,
            hasta
        ) VALUES (
            @contraparteId,
            @personaId,
            @tipoRol,
            @nivelRiesgoActual,
            @frecuenciaActualizacionMeses,
            @ultimaActualizacion,
            @desde,
            @hasta
        );
        """;

    private const string SqlActualizarContraparte = """
        UPDATE pla_contraparte
        SET nivel_riesgo_actual = @nivelRiesgoActual,
            ultima_actualizacion = @ultimaActualizacion
        WHERE contraparte_id = @contraparteId;
        """;

    private const string SqlObtenerFechaOperativaAbierta = """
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

    private const string SqlListarListasVigentes = """
        WITH listas_ordenadas AS (
            SELECT lista_id,
                   fuente,
                   fecha_version,
                   ROW_NUMBER() OVER (PARTITION BY fuente ORDER BY fecha_version DESC, lista_id DESC) AS orden
            FROM pla_lista_control
        )
        SELECT lista_id AS ListaId,
               fuente AS Fuente,
               fecha_version AS FechaVersion
        FROM listas_ordenadas
        WHERE orden = 1
        ORDER BY fuente ASC;
        """;

    private const string SqlInsertarConsultaLista = """
        INSERT INTO pla_consulta_lista (
            consulta_lista_id,
            persona_id,
            lista_id,
            fecha_lista,
            fecha_consulta,
            coincidencia,
            responsable_id,
            archivo_id
        ) VALUES (
            @consultaListaId,
            @personaId,
            @listaId,
            @fechaLista,
            @fechaConsulta,
            @coincidencia,
            @responsableId,
            @archivoId
        );
        """;

    private const string SqlObtenerDiligenciaPorId = """
        SELECT dd_id AS DdId,
               contraparte_id AS ContraparteId,
               tipo AS Tipo,
               etapa AS Etapa,
               fecha_limite_verificacion AS FechaLimiteVerificacion,
               bloquea_operaciones AS BloqueaOperaciones,
               disparador AS Disparador,
               medidas AS Medidas,
               fecha AS Fecha,
               resultado AS Resultado,
               analista_id AS AnalistaId
        FROM pla_debida_diligencia
        WHERE dd_id = @ddId
        LIMIT 1;
        """;

    private const string SqlInsertarDiligencia = """
        INSERT INTO pla_debida_diligencia (
            dd_id,
            contraparte_id,
            tipo,
            etapa,
            fecha_limite_verificacion,
            bloquea_operaciones,
            disparador,
            medidas,
            fecha,
            resultado,
            analista_id
        ) VALUES (
            @ddId,
            @contraparteId,
            @tipo,
            @etapa,
            @fechaLimiteVerificacion,
            @bloqueaOperaciones,
            @disparador,
            @medidas,
            @fecha,
            @resultado,
            @analistaId
        );
        """;

    private const string SqlActualizarDiligenciaEstado = """
        UPDATE pla_debida_diligencia
        SET etapa = @etapa,
            resultado = @resultado
        WHERE dd_id = @ddId;
        """;

    private const string SqlInsertarFormularioConozca = """
        INSERT INTO pla_formulario_conozca (
            formulario_id,
            contraparte_id,
            tipo,
            version_formato,
            datos,
            declara_conflicto_interes,
            firmado,
            archivo_id
        ) VALUES (
            @formularioId,
            @contraparteId,
            @tipo,
            @versionFormato,
            @datos,
            @declaraConflictoInteres,
            @firmado,
            @archivoId
        );
        """;

    private const string SqlInsertarDeclaracionPep = """
        INSERT INTO pla_declaracion_pep (
            pep_id,
            persona_id,
            categoria,
            cargo,
            institucion,
            aprobado_por,
            origen_patrimonio,
            desde,
            hasta,
            relacionados
        ) VALUES (
            @pepId,
            @personaId,
            @categoria,
            @cargo,
            @institucion,
            @aprobadoPor,
            @origenPatrimonio,
            @desde,
            @hasta,
            @relacionados
        );
        """;

    private const string SqlListarFactoresPorMetodologia = """
        SELECT factor_id AS FactorId,
               dimension AS Dimension,
               descripcion AS Descripcion,
               peso AS PesoMillonesimas,
               metodologia_version AS MetodologiaVersion
        FROM pla_factor_riesgo
        WHERE metodologia_version = COALESCE(
            @metodologiaVersion,
            (SELECT MAX(metodologia_version) FROM pla_factor_riesgo)
        )
        ORDER BY dimension ASC, factor_id ASC;
        """;

    private const string SqlInsertarPerfilRiesgo = """
        INSERT INTO pla_perfil_riesgo (
            perfil_riesgo_id,
            contraparte_id,
            fecha,
            puntaje_total,
            nivel,
            metodologia_version
        ) VALUES (
            @perfilRiesgoId,
            @contraparteId,
            @fecha,
            @puntajeTotal,
            @nivel,
            @metodologiaVersion
        );
        """;

    private const string SqlInsertarPerfilRiesgoDetalle = """
        INSERT INTO pla_perfil_riesgo_detalle (
            perfil_riesgo_id,
            factor_id,
            probabilidad,
            impacto,
            valor_ponderado
        ) VALUES (
            @perfilRiesgoId,
            @factorId,
            @probabilidad,
            @impacto,
            @valorPonderado
        );
        """;

    public ContraparteRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    public async Task<PersonaContraparteInfo?> ObtenerPersona(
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
            : new PersonaContraparteInfo(fila.PersonaId, fila.EsPep is { } v ? v != 0 : null);
    }

    public async Task<Contraparte?> ObtenerPorPersonaYRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        string tipoRol,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaContraparte>(
            transaccion,
            SqlObtenerPorPersonaYRol,
            new { personaId, tipoRol },
            ct).ConfigureAwait(false);

        return MapearContraparte(fila);
    }

    public async Task<Contraparte?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid contraparteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaContraparte>(
            transaccion,
            SqlObtenerPorId,
            new { contraparteId },
            ct).ConfigureAwait(false);

        return MapearContraparte(fila);
    }

    public Task InsertarContraparte(
        ITransaccionUnidadDeTrabajo transaccion,
        Contraparte contraparte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(contraparte);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarContraparte,
            new
            {
                contraparteId = contraparte.ContraparteId,
                personaId = contraparte.PersonaId,
                tipoRol = contraparte.TipoRol,
                nivelRiesgoActual = contraparte.NivelRiesgoActual,
                frecuenciaActualizacionMeses = contraparte.FrecuenciaActualizacionMeses,
                ultimaActualizacion = contraparte.UltimaActualizacion,
                desde = contraparte.Desde,
                hasta = contraparte.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public Task ActualizarContraparte(
        ITransaccionUnidadDeTrabajo transaccion,
        Contraparte contraparte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(contraparte);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarContraparte,
            new
            {
                contraparteId = contraparte.ContraparteId,
                nivelRiesgoActual = contraparte.NivelRiesgoActual,
                ultimaActualizacion = contraparte.UltimaActualizacion,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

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

    public async Task<IReadOnlyList<ListaControlVigente>> ListarListasVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarEnTransaccion<ListaControlVigente>(
            transaccion,
            SqlListarListasVigentes,
            parametros: null,
            ct).ConfigureAwait(false);
    }

    public async Task InsertarConsultasListas(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ConsultaLista> consultas,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(consultas);

        foreach (var consulta in consultas)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarConsultaLista,
                new
                {
                    consultaListaId = consulta.ConsultaListaId,
                    personaId = consulta.PersonaId,
                    listaId = consulta.ListaId,
                    fechaLista = consulta.FechaLista,
                    fechaConsulta = consulta.FechaConsultaUtc,
                    coincidencia = consulta.Coincidencia ? 1L : 0L,
                    responsableId = consulta.ResponsableId,
                    archivoId = consulta.ArchivoId?.ToString("D", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    public async Task<DebidaDiligencia?> ObtenerDiligenciaPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ddId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDiligencia>(
            transaccion,
            SqlObtenerDiligenciaPorId,
            new { ddId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : DebidaDiligencia.Reconstituir(
                fila.DdId,
                fila.ContraparteId,
                fila.Tipo,
                fila.Etapa,
                fila.FechaLimiteVerificacion,
                fila.BloqueaOperaciones != 0,
                fila.Disparador,
                fila.Medidas,
                fila.Fecha,
                fila.Resultado,
                fila.AnalistaId);
    }

    public Task InsertarDiligencia(
        ITransaccionUnidadDeTrabajo transaccion,
        DebidaDiligencia diligencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(diligencia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarDiligencia,
            new
            {
                ddId = diligencia.DdId,
                contraparteId = diligencia.ContraparteId,
                tipo = diligencia.Tipo,
                etapa = diligencia.Etapa,
                fechaLimiteVerificacion = diligencia.FechaLimiteVerificacion,
                bloqueaOperaciones = diligencia.BloqueaOperaciones ? 1L : 0L,
                disparador = diligencia.Disparador,
                medidas = diligencia.Medidas,
                fecha = diligencia.Fecha,
                resultado = diligencia.Resultado,
                analistaId = diligencia.AnalistaId,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public Task ActualizarDiligenciaEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        DebidaDiligencia diligencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(diligencia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarDiligenciaEstado,
            new
            {
                ddId = diligencia.DdId,
                etapa = diligencia.Etapa,
                resultado = diligencia.Resultado,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public Task InsertarFormularioConozca(
        ITransaccionUnidadDeTrabajo transaccion,
        FormularioConozcaRegistro formulario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(formulario);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarFormularioConozca,
            new
            {
                formularioId = formulario.FormularioId,
                contraparteId = formulario.ContraparteId,
                tipo = formulario.Tipo,
                versionFormato = formulario.VersionFormato,
                datos = formulario.DatosJson,
                declaraConflictoInteres = formulario.DeclaraConflictoInteres ? 1L : 0L,
                firmado = formulario.FirmadoUtc,
                archivoId = formulario.ArchivoId?.ToString("D", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public Task InsertarDeclaracionPep(
        ITransaccionUnidadDeTrabajo transaccion,
        DeclaracionPep declaracion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(declaracion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarDeclaracionPep,
            new
            {
                pepId = declaracion.PepId,
                personaId = declaracion.PersonaId,
                categoria = declaracion.Categoria,
                cargo = declaracion.Cargo,
                institucion = declaracion.Institucion,
                aprobadoPor = declaracion.AprobadoPor?.ToString("D", CultureInfo.InvariantCulture),
                origenPatrimonio = declaracion.OrigenPatrimonio,
                desde = declaracion.Desde,
                hasta = declaracion.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                relacionados = declaracion.Relacionados,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<FactorRiesgoVigente>> ListarFactoresPorMetodologia(
        ITransaccionUnidadDeTrabajo transaccion,
        int? metodologiaVersion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaFactorRiesgo>(
            transaccion,
            SqlListarFactoresPorMetodologia,
            new { metodologiaVersion },
            ct).ConfigureAwait(false);

        return filas
            .Select(static f => new FactorRiesgoVigente(
                f.FactorId,
                f.Dimension,
                f.Descripcion,
                f.PesoMillonesimas,
                checked((int)f.MetodologiaVersion)))
            .ToArray();
    }

    public async Task InsertarPerfilRiesgo(
        ITransaccionUnidadDeTrabajo transaccion,
        PerfilRiesgo perfil,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(perfil);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarPerfilRiesgo,
            new
            {
                perfilRiesgoId = perfil.PerfilRiesgoId,
                contraparteId = perfil.ContraparteId,
                fecha = perfil.Fecha,
                puntajeTotal = perfil.PuntajeTotal,
                nivel = perfil.Nivel,
                metodologiaVersion = perfil.MetodologiaVersion,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var detalle in perfil.Detalles)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarPerfilRiesgoDetalle,
                new
                {
                    perfilRiesgoId = perfil.PerfilRiesgoId,
                    factorId = detalle.FactorId,
                    probabilidad = detalle.Probabilidad,
                    impacto = detalle.Impacto,
                    valorPonderado = detalle.ValorPonderado,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private static Contraparte? MapearContraparte(FilaContraparte? fila)
    {
        if (fila is null)
        {
            return null;
        }

        DateOnly? hasta = string.IsNullOrWhiteSpace(fila.HastaTexto)
            ? null
            : DateOnly.ParseExact(fila.HastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return Contraparte.Reconstituir(
            fila.ContraparteId,
            fila.PersonaId,
            fila.TipoRol,
            fila.NivelRiesgoActual,
            checked((int)fila.FrecuenciaActualizacionMeses),
            fila.UltimaActualizacion,
            fila.Desde,
            hasta);
    }

    private sealed record FilaPersona(Guid PersonaId, long? EsPep);

    private sealed record FilaContraparte(
        Guid ContraparteId,
        Guid PersonaId,
        string TipoRol,
        string? NivelRiesgoActual,
        long FrecuenciaActualizacionMeses,
        DateOnly UltimaActualizacion,
        DateOnly Desde,
        string? HastaTexto);

    private sealed record FilaDiligencia(
        Guid DdId,
        Guid ContraparteId,
        string Tipo,
        string Etapa,
        DateOnly FechaLimiteVerificacion,
        long BloqueaOperaciones,
        string Disparador,
        string Medidas,
        DateOnly Fecha,
        string? Resultado,
        Guid AnalistaId);

    private sealed class FilaFactorRiesgo
    {
        public Guid FactorId { get; init; }
        public string Dimension { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public long PesoMillonesimas { get; init; }
        public long MetodologiaVersion { get; init; }
    }
}
