using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>
/// Repositorio SQL directo con Dapper para el caso de uso de movimiento de efectivo con bóveda
/// (<c>tes_tipo_transaccion</c>, <c>tes_caja</c>, <c>tes_turno_caja</c>, <c>aud_solicitud_aprobacion</c>;
/// <c>SCRUM-49 / CU-D1.6</c>, <c>ADR-035</c>).
/// </summary>
public sealed class MovimientoBovedaRepositorio : IMovimientoBovedaRepositorio
{
    private const string ColumnasTipoTransaccion = """
        tipo_id AS TipoId,
        codigo AS Codigo,
        modulo AS Modulo,
        naturaleza AS Naturaleza,
        afecta_efectivo AS AfectaEfectivoEntero,
        permitida_norma AS PermitidaNormaEntero,
        requiere_doble_firma AS RequiereDobleFirmaEntero,
        monto_doble_firma AS MontoDobleFirmaCentavos
        """;

    private const string SqlObtenerTipoPorId = $"""
        SELECT {ColumnasTipoTransaccion}
        FROM tes_tipo_transaccion
        WHERE tipo_id = @tipoId
        LIMIT 1;
        """;

    private const string SqlObtenerTipoPorCodigo = $"""
        SELECT {ColumnasTipoTransaccion}
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlObtenerFondoPorOficina = """
        SELECT caja_id AS CajaId,
               oficina_id AS OficinaId,
               tipo AS Tipo,
               limite_efectivo AS LimiteEfectivo
        FROM tes_caja
        WHERE oficina_id = @oficinaId
          AND tipo = 'FONDO'
        ORDER BY caja_id ASC
        LIMIT 1;
        """;

    private const string SqlInsertarIntencionFinanciera = """
        INSERT INTO aud_intencion_financiera (
            intencion_financiera_id, version, tipo_operacion, cuenta_id, componente_id,
            monto_centavos, turno_id, fecha_operativa, solicitante_id,
            payload_canonico_json, huella_intencion, creada_en
        ) VALUES (
            @intencionFinancieraId, @version, @tipoOperacion, @cajaVentanillaId, @tipoTransaccionId,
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
               inf.cuenta_id AS CajaVentanillaIdIntencion,
               inf.componente_id AS TipoTransaccionIdIntencion,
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

    private const string SqlActualizarSaldoSistemaTurno = """
        UPDATE tes_turno_caja
        SET saldo_sistema = saldo_sistema + @deltaCentavos
        WHERE turno_id = @turnoId
          AND estado = 'ABIERTO'
          AND saldo_sistema + @deltaCentavos >= 0;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public MovimientoBovedaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<TipoTransaccionDatos?> ObtenerTipoTransaccionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoTransaccion>(
            transaccion,
            SqlObtenerTipoPorId,
            new { tipoId },
            ct).ConfigureAwait(false);

        return MapearTipo(fila);
    }

    /// <inheritdoc />
    public async Task<TipoTransaccionDatos?> ObtenerTipoTransaccionPorCodigo(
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

        return MapearTipo(fila);
    }

    /// <inheritdoc />
    public async Task<Caja?> ObtenerCajaFondoPorOficina(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid oficinaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCaja>(
            transaccion,
            SqlObtenerFondoPorOficina,
            new { oficinaId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipo = Caja.ParsearTipo(fila.Tipo);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de caja persistido inválido: '{fila.Tipo}'.");
        }

        return Caja.Reconstruir(fila.CajaId, fila.OficinaId, tipo.Valor, fila.LimiteEfectivo);
    }

    /// <inheritdoc />
    public async Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraBovedaEntrada intencion,
        SolicitudAprobacionBovedaEntrada solicitud,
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
                    cajaVentanillaId = intencion.CajaVentanillaId,
                    tipoTransaccionId = intencion.TipoTransaccionId,
                    montoCentavos = intencion.MontoCentavos,
                    turnoId = intencion.TurnoId,
                    fechaOperativa = intencion.FechaOperativa,
                    solicitanteId = intencion.SolicitanteId,
                    payloadCanonicoJson = intencion.PayloadCanonicoJson,
                    huellaIntencion = intencion.HuellaIntencion,
                    creadaEn = intencion.CreadaEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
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
                    fechaSolicitud = solicitud.FechaSolicitudUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                    intencionFinancieraId = solicitud.IntencionFinancieraId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<SolicitudAprobacionBovedaContexto?> ObtenerSolicitudAprobacion(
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

        return new SolicitudAprobacionBovedaContexto(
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
            string.IsNullOrWhiteSpace(fila.CajaVentanillaIdIntencion) ? null : Guid.ParseExact(fila.CajaVentanillaIdIntencion, "D"),
            string.IsNullOrWhiteSpace(fila.TipoTransaccionIdIntencion) ? null : Guid.ParseExact(fila.TipoTransaccionIdIntencion, "D"),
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
    public async Task<bool> ActualizarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        long deltaCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarSaldoSistemaTurno,
                new { turnoId, deltaCentavos },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return filas == 1;
    }

    private static TipoTransaccionDatos? MapearTipo(FilaTipoTransaccion? fila) =>
        fila is null
            ? null
            : new TipoTransaccionDatos(
                Guid.ParseExact(fila.TipoId, "D"),
                fila.Codigo,
                fila.Modulo,
                fila.Naturaleza,
                fila.AfectaEfectivoEntero == 1L,
                fila.PermitidaNormaEntero == 1L,
                fila.RequiereDobleFirmaEntero == 1L,
                Dinero.DeCentavos(fila.MontoDobleFirmaCentavos));

    private sealed class FilaTipoTransaccion
    {
        public string TipoId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Modulo { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public long AfectaEfectivoEntero { get; init; }
        public long PermitidaNormaEntero { get; init; }
        public long RequiereDobleFirmaEntero { get; init; }
        public long MontoDobleFirmaCentavos { get; init; }
    }

    private sealed record FilaCaja(
        Guid CajaId,
        Guid OficinaId,
        string Tipo,
        Dinero LimiteEfectivo);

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
        public string? CajaVentanillaIdIntencion { get; init; }
        public string? TipoTransaccionIdIntencion { get; init; }
        public long? MontoCentavosIntencion { get; init; }
        public string? TurnoIdIntencion { get; init; }
        public string? FechaOperativaIntencionTexto { get; init; }
        public string? SolicitanteIdIntencion { get; init; }
        public string? HuellaIntencion { get; init; }
        public long ConsumidaEntero { get; init; }
    }
}
