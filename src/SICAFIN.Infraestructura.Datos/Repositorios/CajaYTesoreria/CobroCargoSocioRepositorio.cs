using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>
/// Repositorio SQL directo con Dapper para consulta y cobro de cargos del socio
/// (<c>per_cargo_socio</c>, <c>per_concepto_cargo</c>, <c>tes_turno_caja</c>; <c>SCRUM-56 / CU-D1.5</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CobroCargoSocioRepositorio : ICobroCargoSocioRepositorio
{
    private const string SqlObtenerSocioParaCobro = """
        SELECT s.socio_id AS SocioId,
               s.persona_id AS PersonaId,
               s.numero_socio AS NumeroSocio,
               p.identificacion AS Identificacion,
               CASE
                   WHEN p.tipo_persona = 'J' AND p.razon_social IS NOT NULL THEN p.razon_social
                   ELSE trim(p.nombres || ' ' || COALESCE(p.apellidos, ''))
               END AS NombreTitular,
               s.estado AS EstadoSocio
        FROM per_socio s
        JOIN per_persona p ON p.persona_id = s.persona_id
        WHERE (@socioId IS NOT NULL AND s.socio_id = @socioId)
           OR (@socioId IS NULL AND @numeroSocio IS NOT NULL AND s.numero_socio = @numeroSocio)
           OR (@socioId IS NULL AND @numeroSocio IS NULL AND @identificacion IS NOT NULL AND p.identificacion = @identificacion)
        LIMIT 1;
        """;

    private const string SqlListarCargosPendientes = """
        SELECT c.cargo_socio_id AS CargoSocioId,
               c.concepto_id AS ConceptoId,
               cc.codigo AS CodigoConcepto,
               cc.tipo_valor AS TipoValor,
               c.sesion_id AS SesionId,
               c.fecha AS FechaTexto,
               c.valor AS ValorCentavos,
               c.pagado AS PagadoCentavos,
               (c.valor - c.pagado) AS SaldoPendienteCentavos,
               c.estado AS Estado,
               cc.resolucion_id AS ResolucionId
        FROM per_cargo_socio c
        JOIN per_concepto_cargo cc ON cc.concepto_id = c.concepto_id
        WHERE c.socio_id = @socioId
          AND c.estado = 'PENDIENTE'
          AND c.valor > c.pagado
        ORDER BY c.fecha ASC, c.cargo_socio_id ASC;
        """;

    private const string SqlObtenerCargoParaCobro = """
        SELECT c.cargo_socio_id AS CargoSocioId,
               c.socio_id AS SocioId,
               c.concepto_id AS ConceptoId,
               c.sesion_id AS SesionId,
               c.fecha AS FechaTexto,
               c.valor AS Valor,
               c.pagado AS Pagado,
               c.estado AS EstadoTexto,
               c.resolucion_condonacion_id AS ResolucionCondonacionId,
               cc.codigo AS CodigoConcepto,
               cc.resolucion_id AS ResolucionConceptoId
        FROM per_cargo_socio c
        JOIN per_concepto_cargo cc ON cc.concepto_id = c.concepto_id
        WHERE c.cargo_socio_id = @cargoSocioId
        LIMIT 1;
        """;

    private const string SqlObtenerTipoPorCodigo = """
        SELECT tipo_id AS TipoId,
               codigo AS Codigo,
               afecta_efectivo AS AfectaEfectivo,
               permitida_norma AS PermitidaNorma,
               requiere_doble_firma AS RequiereDobleFirma,
               monto_doble_firma AS MontoDobleFirmaCentavos
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlInsertarIntencionFinanciera = """
        INSERT INTO aud_intencion_financiera (
            intencion_financiera_id, version, tipo_operacion, cuenta_id, componente_id,
            monto_centavos, turno_id, fecha_operativa, solicitante_id,
            payload_canonico_json, huella_intencion, creada_en
        ) VALUES (
            @intencionFinancieraId, @version, @tipoOperacion, @cargoSocioId, @conceptoId,
            @montoCentavos, @turnoId, @fechaOperativa, @solicitanteId,
            @payloadCanonicoJson, @huellaIntencion, @creadaEn
        );
        """;

    private const string SqlInsertarSolicitudAprobacion = """
        INSERT INTO aud_solicitud_aprobacion (
            solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id,
            aprobador_id, estado, fecha_solicitud, fecha_resolucion, intencion_financiera_id
        ) VALUES (
            @solicitudAprobacionId, @operacion, @tabla, @registroId, @solicitanteId,
            NULL, 'PENDIENTE', @fechaSolicitud, NULL, @intencionFinancieraId
        );
        """;

    private const string SqlObtenerSolicitudAprobacion = """
        SELECT sa.solicitud_aprobacion_id AS SolicitudAprobacionId,
               sa.operacion AS Operacion,
               sa.tabla AS Tabla,
               sa.registro_id AS RegistroId,
               sa.solicitante_id AS SolicitanteId,
               sa.aprobador_id AS AprobadorId,
               sa.estado AS Estado,
               sa.fecha_solicitud AS FechaSolicitudTexto,
               sa.fecha_resolucion AS FechaResolucionTexto,
               sa.intencion_financiera_id AS IntencionFinancieraId,
               inf.tipo_operacion AS TipoOperacionIntencion,
               inf.cuenta_id AS CargoSocioIdIntencion,
               inf.componente_id AS ConceptoIdIntencion,
               inf.monto_centavos AS MontoCentavosIntencion,
               inf.turno_id AS TurnoIdIntencion,
               inf.fecha_operativa AS FechaOperativaIntencionTexto,
               inf.solicitante_id AS SolicitanteIdIntencion,
               inf.huella_intencion AS HuellaIntencion,
               CASE WHEN EXISTS (
                   SELECT 1
                   FROM tes_transaccion t
                   WHERE t.solicitud_aprobacion_id = sa.solicitud_aprobacion_id
               ) THEN 1 ELSE 0 END AS ConsumidaEntero
        FROM aud_solicitud_aprobacion sa
        LEFT JOIN aud_intencion_financiera inf ON inf.intencion_financiera_id = sa.intencion_financiera_id
        WHERE sa.solicitud_aprobacion_id = @solicitudAprobacionId
        LIMIT 1;
        """;

    private const string SqlActualizarPagoCargo = """
        UPDATE per_cargo_socio
        SET pagado = @pagado,
            estado = @estado
        WHERE cargo_socio_id = @cargoSocioId
          AND estado = 'PENDIENTE';
        """;

    private const string SqlIncrementarSaldoSistemaTurno = """
        UPDATE tes_turno_caja
        SET saldo_sistema = saldo_sistema + @monto
        WHERE turno_id = @turnoId
          AND estado = 'ABIERTO';
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public CobroCargoSocioRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<SocioResumenCobro?> ObtenerSocioParaCobro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? socioId,
        string? numeroSocio,
        string? identificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSocioResumen>(
            transaccion,
            SqlObtenerSocioParaCobro,
            new
            {
                socioId,
                numeroSocio = string.IsNullOrWhiteSpace(numeroSocio) ? null : numeroSocio.Trim(),
                identificacion = string.IsNullOrWhiteSpace(identificacion) ? null : identificacion.Trim(),
            },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new SocioResumenCobro(
                Guid.ParseExact(fila.SocioId, "D"),
                Guid.ParseExact(fila.PersonaId, "D"),
                fila.NumeroSocio,
                fila.Identificacion,
                fila.NombreTitular,
                fila.EstadoSocio);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CargoPendienteSocioResumen>> ListarCargosPendientesSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCargoPendiente>(
            transaccion,
            SqlListarCargosPendientes,
            new { socioId },
            ct).ConfigureAwait(false);

        var resultado = new List<CargoPendienteSocioResumen>(filas.Count);
        foreach (var fila in filas)
        {
            resultado.Add(new CargoPendienteSocioResumen(
                Guid.ParseExact(fila.CargoSocioId, "D"),
                Guid.ParseExact(fila.ConceptoId, "D"),
                fila.CodigoConcepto,
                fila.TipoValor,
                string.IsNullOrWhiteSpace(fila.SesionId) ? null : Guid.ParseExact(fila.SesionId, "D"),
                DateOnly.ParseExact(fila.FechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                fila.ValorCentavos,
                fila.PagadoCentavos,
                fila.SaldoPendienteCentavos,
                fila.Estado,
                string.IsNullOrWhiteSpace(fila.ResolucionId) ? null : Guid.ParseExact(fila.ResolucionId, "D")));
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task<CargoSocioCobroContexto?> ObtenerCargoParaCobro(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cargoSocioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCargoCobro>(
            transaccion,
            SqlObtenerCargoParaCobro,
            new { cargoSocioId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var estado = CargoSocio.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException("El estado almacenado del cargo al socio no es válido.");
        }

        var fecha = DateOnly.ParseExact(fila.FechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var reconstruido = CargoSocio.Reconstruir(
            Guid.ParseExact(fila.CargoSocioId, "D"),
            string.IsNullOrWhiteSpace(fila.SocioId) ? null : Guid.ParseExact(fila.SocioId, "D"),
            Guid.ParseExact(fila.ConceptoId, "D"),
            string.IsNullOrWhiteSpace(fila.SesionId) ? null : Guid.ParseExact(fila.SesionId, "D"),
            fecha,
            fila.Valor,
            fila.Pagado,
            estado.Valor,
            string.IsNullOrWhiteSpace(fila.ResolucionCondonacionId) ? null : Guid.ParseExact(fila.ResolucionCondonacionId, "D"));

        if (reconstruido.EsFallo)
        {
            throw new InvalidOperationException(reconstruido.Error.Mensaje);
        }

        var resolucionConceptoId = string.IsNullOrWhiteSpace(fila.ResolucionConceptoId)
            ? (Guid?)null
            : Guid.ParseExact(fila.ResolucionConceptoId, "D");

        return new CargoSocioCobroContexto(reconstruido.Valor, fila.CodigoConcepto, resolucionConceptoId);
    }

    /// <inheritdoc />
    public async Task<TipoTransaccionCobroCargoDatos?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoTransaccion>(
            transaccion,
            SqlObtenerTipoPorCodigo,
            new { codigo = codigo.Trim() },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new TipoTransaccionCobroCargoDatos(
                Guid.ParseExact(fila.TipoId, "D"),
                fila.Codigo,
                fila.AfectaEfectivo == 1L,
                fila.PermitidaNorma == 1L,
                fila.RequiereDobleFirma == 1L,
                Dinero.DeCentavos(fila.MontoDobleFirmaCentavos));
    }

    /// <inheritdoc />
    public async Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraCobroCargoEntrada intencion,
        SolicitudAprobacionCobroCargoEntrada solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(intencion);
        ArgumentNullException.ThrowIfNull(solicitud);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarIntencionFinanciera,
                new
                {
                    intencionFinancieraId = intencion.IntencionFinancieraId,
                    version = intencion.Version,
                    tipoOperacion = intencion.TipoOperacion,
                    cargoSocioId = intencion.CargoSocioId,
                    conceptoId = intencion.ConceptoId,
                    montoCentavos = intencion.MontoCentavos,
                    turnoId = intencion.TurnoId,
                    fechaOperativa = intencion.FechaOperativa,
                    solicitanteId = intencion.SolicitanteId,
                    payloadCanonicoJson = intencion.PayloadCanonicoJson,
                    huellaIntencion = intencion.HuellaIntencion,
                    creadaEn = intencion.CreadaEnUtc.ToUniversalTime(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSolicitudAprobacion,
                new
                {
                    solicitudAprobacionId = solicitud.SolicitudAprobacionId,
                    operacion = solicitud.Operacion,
                    tabla = solicitud.Tabla,
                    registroId = solicitud.RegistroId,
                    solicitanteId = solicitud.SolicitanteId,
                    fechaSolicitud = solicitud.FechaSolicitudUtc.ToUniversalTime(),
                    intencionFinancieraId = solicitud.IntencionFinancieraId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<SolicitudAprobacionCobroCargoContexto?> ObtenerSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudAprobacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSolicitudAprobacion>(
            transaccion,
            SqlObtenerSolicitudAprobacion,
            new { solicitudAprobacionId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        return new SolicitudAprobacionCobroCargoContexto(
            Guid.ParseExact(fila.SolicitudAprobacionId, "D"),
            fila.Operacion,
            fila.Tabla,
            fila.RegistroId,
            Guid.ParseExact(fila.SolicitanteId, "D"),
            string.IsNullOrWhiteSpace(fila.AprobadorId) ? null : Guid.ParseExact(fila.AprobadorId, "D"),
            fila.Estado,
            DateTimeOffset.Parse(fila.FechaSolicitudTexto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            string.IsNullOrWhiteSpace(fila.FechaResolucionTexto)
                ? null
                : DateTimeOffset.Parse(fila.FechaResolucionTexto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            string.IsNullOrWhiteSpace(fila.IntencionFinancieraId) ? null : Guid.ParseExact(fila.IntencionFinancieraId, "D"),
            fila.TipoOperacionIntencion,
            string.IsNullOrWhiteSpace(fila.CargoSocioIdIntencion) ? null : Guid.ParseExact(fila.CargoSocioIdIntencion, "D"),
            string.IsNullOrWhiteSpace(fila.ConceptoIdIntencion) ? null : Guid.ParseExact(fila.ConceptoIdIntencion, "D"),
            fila.MontoCentavosIntencion,
            string.IsNullOrWhiteSpace(fila.TurnoIdIntencion) ? null : Guid.ParseExact(fila.TurnoIdIntencion, "D"),
            string.IsNullOrWhiteSpace(fila.FechaOperativaIntencionTexto)
                ? null
                : DateOnly.ParseExact(fila.FechaOperativaIntencionTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.SolicitanteIdIntencion) ? null : Guid.ParseExact(fila.SolicitanteIdIntencion, "D"),
            fila.HuellaIntencion,
            fila.ConsumidaEntero == 1L);
    }

    /// <inheritdoc />
    public async Task<bool> ActualizarPagoCargo(
        ITransaccionUnidadDeTrabajo transaccion,
        CargoSocio cargo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cargo);

        var filas = await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarPagoCargo,
                new
                {
                    cargoSocioId = cargo.CargoSocioId,
                    pagado = cargo.Pagado,
                    estado = cargo.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return filas == 1;
    }

    /// <inheritdoc />
    public Task IncrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlIncrementarSaldoSistemaTurno,
                new { turnoId, monto = monto.Centavos },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed class FilaSocioResumen
    {
        public string SocioId { get; init; } = string.Empty;
        public string PersonaId { get; init; } = string.Empty;
        public string NumeroSocio { get; init; } = string.Empty;
        public string Identificacion { get; init; } = string.Empty;
        public string NombreTitular { get; init; } = string.Empty;
        public string EstadoSocio { get; init; } = string.Empty;
    }

    private sealed class FilaCargoPendiente
    {
        public string CargoSocioId { get; init; } = string.Empty;
        public string ConceptoId { get; init; } = string.Empty;
        public string CodigoConcepto { get; init; } = string.Empty;
        public string TipoValor { get; init; } = string.Empty;
        public string? SesionId { get; init; }
        public string FechaTexto { get; init; } = string.Empty;
        public long ValorCentavos { get; init; }
        public long PagadoCentavos { get; init; }
        public long SaldoPendienteCentavos { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? ResolucionId { get; init; }
    }

    private sealed class FilaCargoCobro
    {
        public string CargoSocioId { get; init; } = string.Empty;
        public string? SocioId { get; init; }
        public string ConceptoId { get; init; } = string.Empty;
        public string? SesionId { get; init; }
        public string FechaTexto { get; init; } = string.Empty;
        public long Valor { get; init; }
        public long Pagado { get; init; }
        public string EstadoTexto { get; init; } = string.Empty;
        public string? ResolucionCondonacionId { get; init; }
        public string CodigoConcepto { get; init; } = string.Empty;
        public string? ResolucionConceptoId { get; init; }
    }

    private sealed class FilaTipoTransaccion
    {
        public string TipoId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public long AfectaEfectivo { get; init; }
        public long PermitidaNorma { get; init; }
        public long RequiereDobleFirma { get; init; }
        public long MontoDobleFirmaCentavos { get; init; }
    }

    private sealed class FilaSolicitudAprobacion
    {
        public string SolicitudAprobacionId { get; init; } = string.Empty;
        public string Operacion { get; init; } = string.Empty;
        public string Tabla { get; init; } = string.Empty;
        public string RegistroId { get; init; } = string.Empty;
        public string SolicitanteId { get; init; } = string.Empty;
        public string? AprobadorId { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string FechaSolicitudTexto { get; init; } = string.Empty;
        public string? FechaResolucionTexto { get; init; }
        public string? IntencionFinancieraId { get; init; }
        public string? TipoOperacionIntencion { get; init; }
        public string? CargoSocioIdIntencion { get; init; }
        public string? ConceptoIdIntencion { get; init; }
        public long? MontoCentavosIntencion { get; init; }
        public string? TurnoIdIntencion { get; init; }
        public string? FechaOperativaIntencionTexto { get; init; }
        public string? SolicitanteIdIntencion { get; init; }
        public string? HuellaIntencion { get; init; }
        public long ConsumidaEntero { get; init; }
    }
}
