using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="SolicitudDerechoDatos"/>
/// (<c>aud_solicitud_derecho_datos</c>; <c>CU-D13.7</c>, <c>SCRUM-110</c>, <c>ADR-035</c>).
/// </summary>
public sealed class SolicitudDerechoDatosRepositorio : ISolicitudDerechoDatosRepositorio
{
    private const string PoliticaBitacoraDigitalId = "01920000-0000-7000-8000-0000000000b1";

    private const string SqlSocioExiste = """
        SELECT EXISTS (
            SELECT 1
            FROM per_socio
            WHERE socio_id = @socioId
        );
        """;

    private const string SqlObtenerPorId = """
        SELECT solicitud_derecho_id AS SolicitudDerechoId,
               socio_id AS SocioId,
               derecho AS Derecho,
               recibida AS RecibidaUtc,
               fecha_limite AS FechaLimite,
               respondida AS RespondidaUtc,
               resultado AS Resultado
        FROM aud_solicitud_derecho_datos
        WHERE solicitud_derecho_id = @solicitudDerechoId
        LIMIT 1;
        """;

    private const string SqlListar = """
        SELECT solicitud_derecho_id AS SolicitudDerechoId,
               socio_id AS SocioId,
               derecho AS Derecho,
               recibida AS RecibidaUtc,
               fecha_limite AS FechaLimite,
               respondida AS RespondidaUtc,
               resultado AS Resultado
        FROM aud_solicitud_derecho_datos
        WHERE (@socioId IS NULL OR socio_id = @socioId)
        ORDER BY recibida DESC, solicitud_derecho_id DESC
        LIMIT 500;
        """;

    private const string SqlInsertar = """
        INSERT INTO aud_solicitud_derecho_datos (
            solicitud_derecho_id, socio_id, derecho, recibida, fecha_limite, respondida, resultado
        ) VALUES (
            @solicitudDerechoId, @socioId, @derecho, @recibida, @fechaLimite, @respondida, @resultado
        );
        """;

    private const string SqlActualizarRespuesta = """
        UPDATE aud_solicitud_derecho_datos
        SET respondida = @respondida,
            resultado = @resultado
        WHERE solicitud_derecho_id = @solicitudDerechoId;
        """;

    private const string SqlListarFeriadosVigentes = """
        SELECT DISTINCT fecha
        FROM reg_feriado
        WHERE fecha >= @desde
          AND fecha <= @hasta
          AND vigente_desde <= fecha
          AND (vigente_hasta IS NULL OR vigente_hasta >= fecha)
        ORDER BY fecha ASC;
        """;

    private const string SqlPoliticasConservacion = """
        SELECT COALESCE(MAX(CASE WHEN soporte = 'FISICO' THEN anios END), 10) AS AniosFisico,
               COALESCE(MAX(CASE WHEN soporte = 'DIGITAL' THEN anios END), 15) AS AniosDigital
        FROM aud_politica_retencion;
        """;

    private const string SqlResumenConservacionSocio = """
        SELECT s.estado AS EstadoSocio,
               s.fecha_ingreso AS FechaIngreso,
               s.fecha_salida AS FechaSalida,
               (SELECT COUNT(*) FROM aho_cuenta_ahorro a WHERE a.socio_id = s.socio_id) AS CantidadAhorros,
               (SELECT COUNT(*) FROM aho_cuenta_ahorro a WHERE a.socio_id = s.socio_id AND a.estado <> 'CANCELADA') AS AhorrosActivos,
               (SELECT MAX(COALESCE(a.fecha_cierre, a.fecha_ultimo_movimiento, a.fecha_apertura)) FROM aho_cuenta_ahorro a WHERE a.socio_id = s.socio_id) AS UltimaFechaAhorro,
               (SELECT COUNT(*) FROM cre_credito c WHERE c.socio_id = s.socio_id) AS CantidadCreditos,
               (SELECT COUNT(*) FROM cre_credito c WHERE c.socio_id = s.socio_id AND c.estado <> 'CANCELADO') AS CreditosActivos,
               (SELECT MAX(COALESCE(c.fecha_vencimiento, c.fecha_concesion)) FROM cre_credito c WHERE c.socio_id = s.socio_id) AS UltimaFechaCredito,
               (SELECT COUNT(*) FROM per_consentimiento_datos pc WHERE pc.persona_id = s.persona_id) AS CantidadConsentimientos,
               (SELECT MAX(substr(pc.fecha, 1, 10)) FROM per_consentimiento_datos pc WHERE pc.persona_id = s.persona_id) AS UltimaFechaConsentimiento
        FROM per_socio s
        WHERE s.socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlCabeceraPortabilidad = """
        SELECT s.socio_id AS SocioId,
               p.persona_id AS PersonaId,
               s.numero_socio AS NumeroSocio,
               s.fecha_ingreso AS FechaIngreso,
               s.estado AS EstadoSocio,
               p.tipo_persona AS TipoPersona,
               p.tipo_identificacion AS TipoIdentificacion,
               p.identificacion AS Identificacion,
               p.nombres AS Nombres,
               p.apellidos AS Apellidos,
               p.razon_social AS RazonSocial,
               p.fecha_nacimiento AS FechaNacimiento,
               p.genero AS Genero,
               p.estado_civil AS EstadoCivil,
               p.nacionalidad AS Nacionalidad,
               p.ingreso_mensual AS IngresoMensualCentavos
        FROM per_socio s
        JOIN per_persona p ON p.persona_id = s.persona_id
        WHERE s.socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlDireccionesPortabilidad = """
        SELECT tipo AS Tipo,
               parroquia_id AS ParroquiaId,
               direccion AS Direccion,
               referencia AS Referencia,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta
        FROM per_persona_direccion
        WHERE persona_id = @personaId
        ORDER BY vigente_desde ASC, direccion_id ASC;
        """;

    private const string SqlContactosPortabilidad = """
        SELECT tipo AS Tipo,
               valor AS Valor,
               principal AS Principal
        FROM per_persona_contacto
        WHERE persona_id = @personaId
        ORDER BY principal DESC, tipo ASC, contacto_id ASC;
        """;

    private const string SqlConsentimientosPortabilidad = """
        SELECT consentimiento_id AS ConsentimientoId,
               finalidad AS Finalidad,
               otorgado AS Otorgado,
               fecha AS FechaUtc
        FROM per_consentimiento_datos
        WHERE persona_id = @personaId
        ORDER BY fecha ASC, consentimiento_id ASC;
        """;

    private const string SqlAhorrosPortabilidad = """
        SELECT numero_cuenta AS NumeroCuenta,
               fecha_apertura AS FechaApertura,
               saldo_contable AS SaldoContableCentavos,
               saldo_bloqueado AS SaldoBloqueadoCentavos,
               estado AS Estado
        FROM aho_cuenta_ahorro
        WHERE socio_id = @socioId
        ORDER BY fecha_apertura ASC, cuenta_ahorro_id ASC;
        """;

    private const string SqlCreditosPortabilidad = """
        SELECT numero_operacion AS NumeroOperacion,
               fecha_concesion AS FechaConcesion,
               fecha_vencimiento AS FechaVencimiento,
               monto AS MontoCentavos,
               saldo_capital AS SaldoCapitalCentavos,
               estado AS Estado
        FROM cre_credito
        WHERE socio_id = @socioId
        ORDER BY fecha_concesion ASC, credito_id ASC;
        """;

    private const string SqlUltimoHashBitacora = """
        SELECT hash_actual
        FROM aud_bitacora_auditoria
        ORDER BY evento_id DESC
        LIMIT 1;
        """;

    private const string SqlInsertarBitacora = """
        INSERT INTO aud_bitacora_auditoria (
            sesion_usuario_id,
            politica_retencion_id,
            fecha_hora_utc,
            tabla,
            registro_id,
            accion,
            valor_anterior,
            valor_nuevo,
            motivo,
            hash_anterior,
            hash_actual
        ) VALUES (
            ctx_sesion(),
            @politicaRetencionId,
            @fechaHoraUtc,
            @tabla,
            @registroId,
            @accion,
            @valorAnterior,
            @valorNuevo,
            @motivo,
            @hashAnterior,
            @hashActual
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SolicitudDerechoDatosRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<bool> SocioExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            SqlSocioExiste,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<SolicitudDerechoDatos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudDerechoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaSolicitudDerecho>(new CommandDefinition(
            SqlObtenerPorId,
            new { solicitudDerechoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Materializar(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SolicitudDerechoDatos>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? socioId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<FilaSolicitudDerecho>(new CommandDefinition(
            SqlListar,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Materializar)];
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SolicitudDerechoDatos solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(solicitud);

        // aud_solicitud_derecho_datos.resultado es NOT NULL ('ATENDIDA' | 'NEGADA') mientras respondida es NULL.
        var resultadoPersistido = solicitud.Resultado is { } r
            ? SolicitudDerechoDatos.ResultadoATexto(r)
            : "ATENDIDA";

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                solicitudDerechoId = solicitud.SolicitudDerechoId,
                socioId = solicitud.SocioId,
                derecho = solicitud.DerechoComoTexto(),
                recibida = solicitud.RecibidaUtc,
                fechaLimite = solicitud.FechaLimite,
                respondida = solicitud.RespondidaUtc,
                resultado = resultadoPersistido,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarRespuesta(
        ITransaccionUnidadDeTrabajo transaccion,
        SolicitudDerechoDatos solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(solicitud);

        if (!solicitud.RespondidaUtc.HasValue || !solicitud.Resultado.HasValue)
        {
            throw new InvalidOperationException("La solicitud debe contar con respuesta y resultado antes de persistirse.");
        }

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarRespuesta,
            new
            {
                solicitudDerechoId = solicitud.SolicitudDerechoId,
                respondida = solicitud.RespondidaUtc.Value,
                resultado = SolicitudDerechoDatos.ResultadoATexto(solicitud.Resultado.Value),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<DateOnly>(new CommandDefinition(
            SqlListarFeriadosVigentes,
            new { desde, hasta },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas];
    }

    /// <inheritdoc />
    public async Task<ContextoConservacionTitular> EvaluarConservacionDocumental(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaReferencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var politicas = await transaccion.Conexion.QuerySingleAsync<FilaPoliticas>(new CommandDefinition(
            SqlPoliticasConservacion,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var resumen = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaResumenConservacion>(new CommandDefinition(
            SqlResumenConservacionSocio,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var aniosFisico = Math.Max(SolicitudDerechoDatos.AniosConservacionFisica, checked((int)politicas.AniosFisico));
        var aniosDigital = Math.Max(SolicitudDerechoDatos.AniosConservacionDigital, checked((int)politicas.AniosDigital));

        if (resumen is null)
        {
            return new ContextoConservacionTitular(
                false,
                false,
                false,
                null,
                aniosFisico,
                aniosDigital,
                false,
                "Sin registros asociados al socio.");
        }

        var fechas = new List<DateOnly> { resumen.FechaIngreso };
        if (resumen.FechaSalida is { } fechaSalida)
        {
            fechas.Add(fechaSalida);
        }

        if (resumen.UltimaFechaAhorro is { } ultimaAhorro)
        {
            fechas.Add(ultimaAhorro);
        }

        if (resumen.UltimaFechaCredito is { } ultimaCredito)
        {
            fechas.Add(ultimaCredito);
        }

        if (resumen.UltimaFechaConsentimiento is { } ultimaConsentimiento)
        {
            fechas.Add(ultimaConsentimiento);
        }

        var fechaUltima = fechas.Max();
        var socioActivo = string.Equals(resumen.EstadoSocio, "ACTIVO", StringComparison.Ordinal);
        var tieneProductosActivos = resumen.AhorrosActivos > 0 || resumen.CreditosActivos > 0;
        var dentroDePlazoDigital = fechaUltima.AddYears(aniosDigital) >= fechaReferencia;
        var subsiste = socioActivo || tieneProductosActivos || dentroDePlazoDigital;

        var detalle = string.Create(
            CultureInfo.InvariantCulture,
            $"RGLOPDP Art. 9 y SEPS-2025-0174 Art. 53: conservación obligatoria ({aniosFisico} años físico / {aniosDigital} años digital); estado socio={resumen.EstadoSocio}, cuentas ahorro={resumen.CantidadAhorros}, créditos={resumen.CantidadCreditos}, última fecha={fechaUltima:yyyy-MM-dd}.");

        return new ContextoConservacionTitular(
            resumen.CantidadAhorros > 0,
            resumen.CantidadCreditos > 0,
            resumen.CantidadConsentimientos > 0,
            fechaUltima,
            aniosFisico,
            aniosDigital,
            subsiste,
            detalle);
    }

    /// <inheritdoc />
    public async Task<DatosPortabilidadTitular?> ObtenerDatosPortabilidad(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var cabecera = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCabeceraPortabilidad>(new CommandDefinition(
            SqlCabeceraPortabilidad,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (cabecera is null)
        {
            return null;
        }

        var direcciones = (await transaccion.Conexion.QueryAsync<DireccionPortabilidad>(new CommandDefinition(
            SqlDireccionesPortabilidad,
            new { personaId = cabecera.PersonaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        var contactos = (await transaccion.Conexion.QueryAsync<FilaContacto>(new CommandDefinition(
            SqlContactosPortabilidad,
            new { personaId = cabecera.PersonaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false))
            .Select(static c => new ContactoPortabilidad(c.Tipo, c.Valor, c.Principal != 0))
            .ToArray();

        var consentimientos = (await transaccion.Conexion.QueryAsync<FilaConsentimiento>(new CommandDefinition(
            SqlConsentimientosPortabilidad,
            new { personaId = cabecera.PersonaId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false))
            .Select(static c => new ConsentimientoPortabilidad(c.ConsentimientoId, c.Finalidad, c.Otorgado != 0, c.FechaUtc))
            .ToArray();

        var cuentasAhorro = (await transaccion.Conexion.QueryAsync<CuentaAhorroPortabilidad>(new CommandDefinition(
            SqlAhorrosPortabilidad,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        var creditos = (await transaccion.Conexion.QueryAsync<CreditoPortabilidad>(new CommandDefinition(
            SqlCreditosPortabilidad,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        return new DatosPortabilidadTitular(
            cabecera.SocioId,
            cabecera.PersonaId,
            cabecera.NumeroSocio,
            cabecera.FechaIngreso,
            cabecera.EstadoSocio,
            cabecera.TipoPersona,
            cabecera.TipoIdentificacion,
            cabecera.Identificacion,
            cabecera.Nombres,
            cabecera.Apellidos,
            cabecera.RazonSocial,
            cabecera.FechaNacimiento,
            cabecera.Genero,
            cabecera.EstadoCivil,
            cabecera.Nacionalidad,
            cabecera.IngresoMensualCentavos,
            direcciones,
            contactos,
            consentimientos,
            cuentasAhorro,
            creditos);
    }

    /// <inheritdoc />
    public async Task RegistrarEventoBitacora(
        ITransaccionUnidadDeTrabajo transaccion,
        string tabla,
        string registroId,
        string accion,
        string? valorAnteriorJson,
        string? valorNuevoJson,
        string motivo,
        DateTimeOffset fechaUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(tabla);
        ArgumentException.ThrowIfNullOrWhiteSpace(registroId);
        ArgumentException.ThrowIfNullOrWhiteSpace(accion);
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        var hashAnterior = await transaccion.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            SqlUltimoHashBitacora,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var fechaHoraUtc = fechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var cadena = string.Concat(
            hashAnterior ?? string.Empty,
            "|",
            fechaHoraUtc,
            "|",
            tabla,
            "|",
            registroId,
            "|",
            accion,
            "|",
            valorAnteriorJson ?? string.Empty,
            "|",
            valorNuevoJson ?? string.Empty);
        var hashActual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(cadena)));

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarBitacora,
            new
            {
                politicaRetencionId = PoliticaBitacoraDigitalId,
                fechaHoraUtc,
                tabla,
                registroId,
                accion,
                valorAnterior = valorAnteriorJson,
                valorNuevo = valorNuevoJson,
                motivo = motivo.Length <= 2000 ? motivo : motivo[..2000],
                hashAnterior,
                hashActual,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static SolicitudDerechoDatos Materializar(FilaSolicitudDerecho fila)
    {
        var derecho = SolicitudDerechoDatos.ParsearDerecho(fila.Derecho);
        if (derecho.EsFallo)
        {
            throw new InvalidOperationException(
                $"Registro de aud_solicitud_derecho_datos '{fila.SolicitudDerechoId:D}' contiene derecho inválido: '{fila.Derecho}'.");
        }

        ResultadoSolicitudDerecho? resultado = null;
        if (fila.RespondidaUtc.HasValue)
        {
            var res = SolicitudDerechoDatos.ParsearResultado(fila.Resultado);
            if (res.EsFallo)
            {
                throw new InvalidOperationException(
                    $"Registro de aud_solicitud_derecho_datos '{fila.SolicitudDerechoId:D}' contiene resultado inválido: '{fila.Resultado}'.");
            }

            resultado = res.Valor;
        }

        return SolicitudDerechoDatos.Reconstruir(
            fila.SolicitudDerechoId,
            fila.SocioId,
            derecho.Valor,
            fila.RecibidaUtc,
            fila.FechaLimite,
            fila.RespondidaUtc,
            resultado);
    }

    private sealed class FilaSolicitudDerecho
    {
        public Guid SolicitudDerechoId { get; init; }
        public Guid SocioId { get; init; }
        public string Derecho { get; init; } = string.Empty;
        public DateTimeOffset RecibidaUtc { get; init; }
        public DateOnly FechaLimite { get; init; }
        public DateTimeOffset? RespondidaUtc { get; init; }
        public string Resultado { get; init; } = string.Empty;
    }

    private sealed class FilaPoliticas
    {
        public long AniosFisico { get; init; }
        public long AniosDigital { get; init; }
    }

    private sealed class FilaResumenConservacion
    {
        public string EstadoSocio { get; init; } = string.Empty;
        public DateOnly FechaIngreso { get; init; }
        public DateOnly? FechaSalida { get; init; }
        public long CantidadAhorros { get; init; }
        public long AhorrosActivos { get; init; }
        public DateOnly? UltimaFechaAhorro { get; init; }
        public long CantidadCreditos { get; init; }
        public long CreditosActivos { get; init; }
        public DateOnly? UltimaFechaCredito { get; init; }
        public long CantidadConsentimientos { get; init; }
        public DateOnly? UltimaFechaConsentimiento { get; init; }
    }

    private sealed class FilaCabeceraPortabilidad
    {
        public Guid SocioId { get; init; }
        public Guid PersonaId { get; init; }
        public string NumeroSocio { get; init; } = string.Empty;
        public DateOnly FechaIngreso { get; init; }
        public string EstadoSocio { get; init; } = string.Empty;
        public string TipoPersona { get; init; } = string.Empty;
        public string TipoIdentificacion { get; init; } = string.Empty;
        public string Identificacion { get; init; } = string.Empty;
        public string Nombres { get; init; } = string.Empty;
        public string? Apellidos { get; init; }
        public string? RazonSocial { get; init; }
        public DateOnly FechaNacimiento { get; init; }
        public string Genero { get; init; } = string.Empty;
        public string EstadoCivil { get; init; } = string.Empty;
        public string Nacionalidad { get; init; } = string.Empty;
        public long IngresoMensualCentavos { get; init; }
    }

    private sealed class FilaContacto
    {
        public string Tipo { get; init; } = string.Empty;
        public string Valor { get; init; } = string.Empty;
        public long Principal { get; init; }
    }

    private sealed class FilaConsentimiento
    {
        public Guid ConsentimientoId { get; init; }
        public string Finalidad { get; init; } = string.Empty;
        public long Otorgado { get; init; }
        public DateTimeOffset FechaUtc { get; init; }
    }
}
