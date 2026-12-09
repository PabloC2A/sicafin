using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para análisis de capacidad de pago, consulta manual de buró
/// y verificación de vinculación (<c>cre_analisis_credito</c>, <c>cre_consulta_buro</c>,
/// <c>per_consentimiento_datos</c>, <c>per_persona_relacion</c>; <c>SCRUM-69</c>, <c>ADR-035</c>).
/// </summary>
public sealed class AnalisisCreditoRepositorio : IAnalisisCreditoRepositorio
{
    private const string SqlObtenerPorSolicitudId = """
        SELECT analisis_id AS AnalisisId,
               solicitud_id AS SolicitudId,
               ingresos AS Ingresos,
               gastos AS Gastos,
               capacidad_pago AS CapacidadPago,
               cuota_propuesta AS CuotaPropuesta,
               ratio_endeudamiento AS RatioEndeudamiento,
               sobreendeudado AS SobreendeudadoEntero,
               puntaje_caracter AS PuntajeCaracter,
               puntaje_capacidad AS PuntajeCapacidad,
               puntaje_capital AS PuntajeCapital,
               puntaje_colateral AS PuntajeColateral,
               puntaje_condiciones AS PuntajeCondiciones,
               recomendacion AS Recomendacion,
               analista_id AS AnalistaId
        FROM cre_analisis_credito
        WHERE solicitud_id = @solicitudId
        LIMIT 1;
        """;

    private const string SqlInsertarAnalisis = """
        INSERT INTO cre_analisis_credito (
            analisis_id, solicitud_id, ingresos, gastos, capacidad_pago, cuota_propuesta,
            ratio_endeudamiento, sobreendeudado, puntaje_caracter, puntaje_capacidad,
            puntaje_capital, puntaje_colateral, puntaje_condiciones, recomendacion, analista_id
        ) VALUES (
            @analisisId, @solicitudId, @ingresos, @gastos, @capacidadPago, @cuotaPropuesta,
            @ratioEndeudamiento, @sobreendeudado, @puntajeCaracter, @puntajeCapacidad,
            @puntajeCapital, @puntajeColateral, @puntajeCondiciones, @recomendacion, @analistaId
        );
        """;

    private const string SqlInsertarConsultaBuro = """
        INSERT INTO cre_consulta_buro (
            consulta_buro_id, analisis_id, buro, fecha, puntaje,
            deuda_sistema, max_dias_mora, consentimiento_id, archivo_id
        ) VALUES (
            @consultaBuroId, @analisisId, @buro, @fecha, @puntaje,
            @deudaSistema, @maxDiasMora, @consentimientoId, @archivoId
        );
        """;

    private const string SqlObtenerConsultaBuroPorAnalisisId = """
        SELECT consulta_buro_id AS ConsultaBuroId,
               analisis_id AS AnalisisId,
               buro AS Buro,
               fecha AS FechaUtc,
               puntaje AS Puntaje,
               deuda_sistema AS DeudaSistema,
               max_dias_mora AS MaxDiasMora,
               consentimiento_id AS ConsentimientoId,
               archivo_id AS ArchivoId
        FROM cre_consulta_buro
        WHERE analisis_id = @analisisId
        ORDER BY fecha DESC, consulta_buro_id DESC
        LIMIT 1;
        """;

    private const string SqlObtenerPersonaIdDeSocio = """
        SELECT persona_id
        FROM per_socio
        WHERE socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlListarPersonasDignatariosOEmpleadosVigentes = """
        SELECT DISTINCT s.persona_id
        FROM gob_dignatario d
        JOIN per_socio s ON s.socio_id = d.socio_id
        WHERE d.posesion <= @fechaOperativa
          AND (d.cese IS NULL OR d.cese > @fechaOperativa)
        UNION
        SELECT DISTINCT e.persona_id
        FROM per_empleado e
        WHERE e.fecha_ingreso <= @fechaOperativa
          AND (e.fecha_salida IS NULL OR e.fecha_salida > @fechaOperativa);
        """;

    private const string SqlListarRelacionesVigentesPersona = """
        SELECT r.persona_origen_id AS PersonaOrigenId,
               r.persona_destino_id AS PersonaDestinoId,
               t.codigo AS TipoCodigo,
               r.grado AS Grado,
               t.grado_maximo AS GradoMaximo
        FROM per_persona_relacion r
        JOIN per_tipo_relacion t ON t.tipo_relacion_id = r.tipo_relacion_id
        WHERE (r.persona_origen_id = @personaId OR r.persona_destino_id = @personaId)
          AND r.vigente_desde <= @fechaOperativa
          AND (r.vigente_hasta IS NULL OR r.vigente_hasta >= @fechaOperativa);
        """;

    private const string SqlListarConsentimientosPersona = """
        SELECT consentimiento_id AS ConsentimientoId,
               finalidad AS Finalidad,
               otorgado AS OtorgadoEntero,
               fecha AS FechaUtc
        FROM per_consentimiento_datos
        WHERE persona_id = @personaId
        ORDER BY fecha ASC, rowid ASC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public AnalisisCreditoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<AnalisisCredito?> ObtenerPorSolicitudId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaAnalisis>(
            transaccion,
            SqlObtenerPorSolicitudId,
            new { solicitudId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var recomendacion = AnalisisCredito.ParsearRecomendacion(fila.Recomendacion);
        if (recomendacion.EsFallo)
        {
            throw new InvalidOperationException($"Recomendación no reconocida en cre_analisis_credito: {fila.Recomendacion}");
        }

        var buro = await ObtenerConsultaBuroPorAnalisisId(transaccion, fila.AnalisisId, ct).ConfigureAwait(false);

        return AnalisisCredito.Reconstruir(
            fila.AnalisisId,
            fila.SolicitudId,
            fila.Ingresos,
            fila.Gastos,
            Dinero.Cero,
            fila.CapacidadPago,
            fila.CuotaPropuesta,
            fila.RatioEndeudamiento,
            fila.SobreendeudadoEntero == 1L,
            checked((int)fila.PuntajeCaracter),
            checked((int)fila.PuntajeCapacidad),
            checked((int)fila.PuntajeCapital),
            checked((int)fila.PuntajeColateral),
            checked((int)fila.PuntajeCondiciones),
            recomendacion.Valor,
            fila.AnalistaId ?? Guid.Empty,
            socioVinculado: false,
            buro);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        AnalisisCredito analisis,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(analisis);
        ManejadoresDeTipo.Registrar();

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarAnalisis,
                new
                {
                    analisisId = analisis.AnalisisId,
                    solicitudId = analisis.SolicitudId,
                    ingresos = analisis.Ingresos.Centavos,
                    gastos = analisis.Gastos.Centavos,
                    capacidadPago = analisis.CapacidadPago.Centavos,
                    cuotaPropuesta = analisis.CuotaPropuesta.Centavos,
                    ratioEndeudamiento = analisis.RatioEndeudamiento.Millonesimas,
                    sobreendeudado = analisis.Sobreendeudado ? 1 : 0,
                    puntajeCaracter = analisis.PuntajeCaracter,
                    puntajeCapacidad = analisis.PuntajeCapacidad,
                    puntajeCapital = analisis.PuntajeCapital,
                    puntajeColateral = analisis.PuntajeColateral,
                    puntajeCondiciones = analisis.PuntajeCondiciones,
                    recomendacion = analisis.RecomendacionComoTexto(),
                    analistaId = analisis.AnalistaId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarConsultaBuro(
        ITransaccionUnidadDeTrabajo transaccion,
        ConsultaBuroManual consultaBuro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(consultaBuro);
        ManejadoresDeTipo.Registrar();

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarConsultaBuro,
                new
                {
                    consultaBuroId = consultaBuro.ConsultaBuroId,
                    analisisId = consultaBuro.AnalisisId,
                    buro = consultaBuro.Buro,
                    fecha = consultaBuro.FechaUtc,
                    puntaje = consultaBuro.Puntaje,
                    deudaSistema = consultaBuro.DeudaSistema.Centavos,
                    maxDiasMora = consultaBuro.MaxDiasMora,
                    consentimientoId = consultaBuro.ConsentimientoId,
                    archivoId = consultaBuro.ArchivoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<ConsultaBuroManual?> ObtenerConsultaBuroPorAnalisisId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid analisisId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaConsultaBuro>(
            transaccion,
            SqlObtenerConsultaBuroPorAnalisisId,
            new { analisisId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : ConsultaBuroManual.Reconstruir(
                fila.ConsultaBuroId,
                fila.AnalisisId,
                fila.Buro,
                fila.FechaUtc,
                checked((int)fila.Puntaje),
                fila.DeudaSistema,
                checked((int)fila.MaxDiasMora),
                fila.ConsentimientoId,
                fila.ArchivoId);
    }

    /// <inheritdoc />
    public async Task<DatosVinculacionSocio?> ObtenerDatosVinculacionSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var personaId = await ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlObtenerPersonaIdDeSocio,
            new { socioId },
            ct).ConfigureAwait(false);

        if (!personaId.HasValue)
        {
            return null;
        }

        var personasVinculantes = await ConsultaSql.ConsultarEnTransaccion<Guid>(
            transaccion,
            SqlListarPersonasDignatariosOEmpleadosVigentes,
            new { fechaOperativa },
            ct).ConfigureAwait(false);

        var relaciones = await ConsultaSql.ConsultarEnTransaccion<FilaRelacion>(
            transaccion,
            SqlListarRelacionesVigentesPersona,
            new { personaId = personaId.Value, fechaOperativa },
            ct).ConfigureAwait(false);

        return new DatosVinculacionSocio(
            socioId,
            personaId.Value,
            personasVinculantes.ToHashSet(),
            relaciones.Select(r => new VinculoPersonaEvaluacion(
                r.PersonaOrigenId,
                r.PersonaDestinoId,
                r.TipoCodigo,
                r.Grado.HasValue ? checked((int)r.Grado.Value) : null,
                checked((int)r.GradoMaximo))).ToArray());
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerConsentimientoBuroVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        Guid? consentimientoIdSolicitado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaConsentimiento>(
            transaccion,
            SqlListarConsentimientosPersona,
            new { personaId },
            ct).ConfigureAwait(false);

        if (filas.Count == 0)
        {
            return null;
        }

        var estadoPorFinalidad = new Dictionary<string, (Guid ConsentimientoId, bool Otorgado)>(StringComparer.OrdinalIgnoreCase);
        FilaConsentimiento? solicitado = null;

        foreach (var fila in filas)
        {
            var otorgado = fila.OtorgadoEntero == 1L;
            estadoPorFinalidad[fila.Finalidad.Trim()] = (fila.ConsentimientoId, otorgado);
            if (consentimientoIdSolicitado is { } buscado && fila.ConsentimientoId == buscado)
            {
                solicitado = fila;
            }
        }

        if (consentimientoIdSolicitado.HasValue)
        {
            if (solicitado is null || solicitado.OtorgadoEntero != 1L)
            {
                return null;
            }

            return estadoPorFinalidad.TryGetValue(solicitado.Finalidad.Trim(), out var vigente) && vigente.Otorgado
                ? solicitado.ConsentimientoId
                : null;
        }

        // Sin identificador específico, prioriza un consentimiento vigente cuya finalidad mencione buró o crédito, o el más reciente vigente.
        Guid? respaldo = null;
        foreach (var kvp in estadoPorFinalidad)
        {
            if (!kvp.Value.Otorgado)
            {
                continue;
            }

            if (kvp.Key.Contains("BURO", StringComparison.OrdinalIgnoreCase)
                || kvp.Key.Contains("BURÓ", StringComparison.OrdinalIgnoreCase)
                || kvp.Key.Contains("CREDITO", StringComparison.OrdinalIgnoreCase)
                || kvp.Key.Contains("CRÉDITO", StringComparison.OrdinalIgnoreCase))
            {
                return kvp.Value.ConsentimientoId;
            }

            respaldo = kvp.Value.ConsentimientoId;
        }

        return respaldo;
    }

    private sealed class FilaAnalisis
    {
        public Guid AnalisisId { get; init; }
        public Guid SolicitudId { get; init; }
        public Dinero Ingresos { get; init; }
        public Dinero Gastos { get; init; }
        public Dinero CapacidadPago { get; init; }
        public Dinero CuotaPropuesta { get; init; }
        public Tasa RatioEndeudamiento { get; init; }
        public long SobreendeudadoEntero { get; init; }
        public long PuntajeCaracter { get; init; }
        public long PuntajeCapacidad { get; init; }
        public long PuntajeCapital { get; init; }
        public long PuntajeColateral { get; init; }
        public long PuntajeCondiciones { get; init; }
        public string Recomendacion { get; init; } = string.Empty;
        public Guid? AnalistaId { get; init; }
    }

    private sealed class FilaConsultaBuro
    {
        public Guid ConsultaBuroId { get; init; }
        public Guid AnalisisId { get; init; }
        public string Buro { get; init; } = string.Empty;
        public DateTimeOffset FechaUtc { get; init; }
        public long Puntaje { get; init; }
        public Dinero DeudaSistema { get; init; }
        public long MaxDiasMora { get; init; }
        public Guid ConsentimientoId { get; init; }
        public Guid? ArchivoId { get; init; }
    }

    private sealed class FilaRelacion
    {
        public Guid PersonaOrigenId { get; init; }
        public Guid PersonaDestinoId { get; init; }
        public string TipoCodigo { get; init; } = string.Empty;
        public long? Grado { get; init; }
        public long GradoMaximo { get; init; }
    }

    private sealed class FilaConsentimiento
    {
        public Guid ConsentimientoId { get; init; }
        public string Finalidad { get; init; } = string.Empty;
        public long OtorgadoEntero { get; init; }
        public DateTimeOffset FechaUtc { get; init; }
    }
}
