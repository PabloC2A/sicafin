using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>cre_desembolso</c>, órdenes de pago bancarias en
/// <c>tes_movimiento_bancario</c>, liberación de bloqueos de garantes en <c>aho_bloqueo_ahorro</c>
/// e intención/doble firma (<c>SCRUM-73 / CU-D5.6</c>, <c>ADR-035</c>).
/// </summary>
public sealed class DesembolsoCreditoRepositorio : IDesembolsoCreditoRepositorio
{
    private const string SqlObtenerPorCreditoId = """
        SELECT desembolso_id AS DesembolsoId,
               credito_id AS CreditoId,
               transaccion_id AS TransaccionId,
               cuenta_ahorro_id AS CuentaAhorroId,
               valor_bruto AS ValorBrutoCentavos,
               pct_retencion_reserva AS PctRetencionReservaMillonesimas,
               valor_retenido_reserva AS ValorRetenidoReservaCentavos,
               monto_adicional_novacion AS MontoAdicionalNovacionCentavos,
               otros_descuentos AS OtrosDescuentosCentavos,
               valor_neto AS ValorNetoCentavos,
               fecha AS Fecha
        FROM cre_desembolso
        WHERE credito_id = @creditoId
        LIMIT 1;
        """;

    private const string SqlInsertarDesembolso = """
        INSERT INTO cre_desembolso (
            desembolso_id, credito_id, transaccion_id, cuenta_ahorro_id,
            valor_bruto, pct_retencion_reserva, valor_retenido_reserva,
            monto_adicional_novacion, otros_descuentos, valor_neto, fecha
        ) VALUES (
            @desembolsoId, @creditoId, @transaccionId, @cuentaAhorroId,
            @valorBruto, @pctRetencionReserva, @valorRetenidoReserva,
            @montoAdicionalNovacion, @otrosDescuentos, @valorNeto, @fecha
        );
        """;

    private const string SqlObtenerTipoPorCodigo = """
        SELECT tipo_id
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlObtenerReglaDobleFirma = """
        SELECT requiere_doble_firma AS RequiereDobleFirma,
               monto_doble_firma AS MontoDobleFirmaCentavos
        FROM tes_tipo_transaccion
        WHERE tipo_id = @tipoId
        LIMIT 1;
        """;

    private const string SqlListarBloqueosVigentesPorCredito = """
        SELECT b.bloqueo_id AS BloqueoId,
               b.cuenta_ahorro_id AS CuentaAhorroIdTexto,
               b.tipo AS TipoTexto,
               b.credito_id AS CreditoIdTexto,
               b.valor AS ValorCentavos,
               b.desde AS Desde,
               b.hasta AS HastaTexto,
               b.estado AS EstadoTexto,
               b.orden_numero AS OrdenNumero,
               b.orden_autoridad AS OrdenAutoridad,
               b.orden_recibida_en AS OrdenRecibidaEnTexto,
               b.ratificacion_numero AS RatificacionNumero,
               b.levantamiento_numero AS LevantamientoNumero
        FROM aho_bloqueo_ahorro b
        WHERE b.credito_id = @creditoId
          AND b.estado = 'VIGENTE'
          AND b.hasta IS NULL
        ORDER BY b.desde ASC, b.rowid ASC;
        """;

    private const string SqlExisteCuentaInstitucional = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM tes_cuenta_institucional
            WHERE cuenta_inst_id = @cuentaInstitucionalId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertarMovimientoBancario = """
        INSERT INTO tes_movimiento_bancario (
            mov_banco_id, tipo, cuenta_inst_id, transaccion_id, fecha, valor, referencia
        ) VALUES (
            @movBancoId, @tipo, @cuentaInstId, @transaccionId, @fecha, @valor, @referencia
        );
        """;

    private const string SqlInsertarIntencionFinanciera = """
        INSERT INTO aud_intencion_financiera (
            intencion_financiera_id, version, tipo_operacion, cuenta_id, componente_id,
            monto_centavos, turno_id, fecha_operativa, solicitante_id,
            payload_canonico_json, huella_intencion, creada_en
        ) VALUES (
            @intencionFinancieraId, @version, @tipoOperacion, @cuentaId, NULL,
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
               sa.intencion_financiera_id AS IntencionFinancieraId,
               inf.tipo_operacion AS TipoOperacionIntencion,
               inf.cuenta_id AS CuentaIdIntencion,
               inf.monto_centavos AS MontoCentavosIntencion,
               inf.turno_id AS TurnoIdIntencion,
               inf.fecha_operativa AS FechaOperativaIntencion,
               inf.solicitante_id AS SolicitanteIdIntencion,
               inf.huella_intencion AS HuellaIntencion,
               EXISTS (
                   SELECT 1
                   FROM tes_transaccion t
                   WHERE t.solicitud_aprobacion_id = sa.solicitud_aprobacion_id
               ) AS Consumida
        FROM aud_solicitud_aprobacion sa
        LEFT JOIN aud_intencion_financiera inf ON inf.intencion_financiera_id = sa.intencion_financiera_id
        WHERE sa.solicitud_aprobacion_id = @solicitudAprobacionId
        LIMIT 1;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public DesembolsoCreditoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<DesembolsoCredito?> ObtenerPorCreditoId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDesembolso>(
            transaccion,
            SqlObtenerPorCreditoId,
            new { creditoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : DesembolsoCredito.Reconstruir(
                fila.DesembolsoId,
                fila.CreditoId,
                fila.TransaccionId,
                fila.CuentaAhorroId,
                Dinero.DeCentavos(fila.ValorBrutoCentavos),
                Tasa.DeMillonesimas(fila.PctRetencionReservaMillonesimas ?? 0L),
                Dinero.DeCentavos(fila.ValorRetenidoReservaCentavos),
                Dinero.DeCentavos(fila.MontoAdicionalNovacionCentavos),
                Dinero.DeCentavos(fila.OtrosDescuentosCentavos),
                Dinero.DeCentavos(fila.ValorNetoCentavos),
                fila.Fecha);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        DesembolsoCredito desembolso,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(desembolso);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarDesembolso,
            new
            {
                desembolsoId = desembolso.DesembolsoId,
                creditoId = desembolso.CreditoId,
                transaccionId = desembolso.TransaccionId,
                cuentaAhorroId = desembolso.CuentaAhorroId,
                valorBruto = desembolso.ValorBruto.Centavos,
                pctRetencionReserva = desembolso.PctRetencionReserva.Millonesimas,
                valorRetenidoReserva = desembolso.ValorRetenidoReserva.Centavos,
                montoAdicionalNovacion = desembolso.MontoAdicionalNovacion.Centavos,
                otrosDescuentos = desembolso.OtrosDescuentos.Centavos,
                valorNeto = desembolso.ValorNeto.Centavos,
                fecha = desembolso.Fecha,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerTipoTransaccionIdPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlObtenerTipoPorCodigo,
            new { codigo },
            ct);
    }

    /// <inheritdoc />
    public async Task<(bool RequiereDobleFirma, Dinero MontoDobleFirma)?> ObtenerReglaDobleFirmaTipoTransaccion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaReglaDobleFirma>(
            transaccion,
            SqlObtenerReglaDobleFirma,
            new { tipoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : (fila.RequiereDobleFirma != 0L, Dinero.DeCentavos(fila.MontoDobleFirmaCentavos));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BloqueoAhorro>> ListarBloqueosVigentesPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaBloqueo>(
            transaccion,
            SqlListarBloqueosVigentesPorCredito,
            new { creditoId },
            ct).ConfigureAwait(false);

        return filas.Select(MapearBloqueo).ToArray();
    }

    /// <inheritdoc />
    public async Task<bool> ExisteCuentaInstitucional(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaInstitucionalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteCuentaInstitucional,
            new { cuentaInstitucionalId },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public Task InsertarMovimientoBancario(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid movBancoId,
        string tipo,
        Guid cuentaInstitucionalId,
        Guid transaccionId,
        DateOnly fecha,
        Dinero valor,
        string referencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipo);
        ArgumentException.ThrowIfNullOrWhiteSpace(referencia);

        var refLimpia = referencia.Trim();
        if (refLimpia.Length > 200)
        {
            refLimpia = refLimpia[..200];
        }

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarMovimientoBancario,
            new
            {
                movBancoId,
                tipo = tipo.Trim(),
                cuentaInstId = cuentaInstitucionalId,
                transaccionId,
                fecha,
                valor = valor.Centavos,
                referencia = refLimpia,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraDesembolsoEntrada intencion,
        SolicitudAprobacionDesembolsoEntrada solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(intencion);
        ArgumentNullException.ThrowIfNull(solicitud);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarIntencionFinanciera,
            new
            {
                intencionFinancieraId = intencion.IntencionFinancieraId,
                version = intencion.Version,
                tipoOperacion = intencion.TipoOperacion,
                cuentaId = intencion.CuentaAhorroId.ToString("D", CultureInfo.InvariantCulture),
                montoCentavos = intencion.MontoCentavos,
                turnoId = intencion.TurnoId?.ToString("D", CultureInfo.InvariantCulture),
                fechaOperativa = intencion.FechaOperativa,
                solicitanteId = intencion.SolicitanteId,
                payloadCanonicoJson = intencion.PayloadCanonicoJson,
                huellaIntencion = intencion.HuellaIntencion,
                creadaEn = intencion.CreadaEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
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
    public async Task RegistrarBloqueoEncaje(
        ITransaccionUnidadDeTrabajo transaccion,
        BloqueoAhorro bloqueo,
        CuentaAhorro cuentaAhorro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(bloqueo);
        ArgumentNullException.ThrowIfNull(cuentaAhorro);

        const string sqlInsertarBloqueo = """
            INSERT INTO aho_bloqueo_ahorro (
                bloqueo_id, cuenta_ahorro_id, tipo, credito_id, valor, desde, estado
            ) VALUES (
                @bloqueoId, @cuentaAhorroId, @tipo, @creditoId, @valor, @desde, @estado
            );
            """;

        const string sqlActualizarSaldoBloqueado = """
            UPDATE aho_cuenta_ahorro
            SET saldo_bloqueado = @saldoBloqueado
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlInsertarBloqueo,
            new
            {
                bloqueoId = bloqueo.BloqueoId,
                cuentaAhorroId = cuentaAhorro.CuentaAhorroId,
                tipo = bloqueo.TipoComoTexto(),
                creditoId = bloqueo.CreditoId,
                valor = bloqueo.Valor.Centavos,
                desde = bloqueo.Desde,
                estado = bloqueo.EstadoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlActualizarSaldoBloqueado,
            new
            {
                cuentaAhorroId = cuentaAhorro.CuentaAhorroId,
                saldoBloqueado = cuentaAhorro.SaldoBloqueado.Centavos,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<SolicitudAprobacionDesembolsoContexto?> ObtenerSolicitudAprobacion(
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

        Guid? aprobadorId = string.IsNullOrWhiteSpace(fila.AprobadorId) ? null : Guid.ParseExact(fila.AprobadorId, "D");
        Guid? intencionId = string.IsNullOrWhiteSpace(fila.IntencionFinancieraId) ? null : Guid.ParseExact(fila.IntencionFinancieraId, "D");
        Guid? cuentaIdInt = string.IsNullOrWhiteSpace(fila.CuentaIdIntencion) ? null : Guid.ParseExact(fila.CuentaIdIntencion, "D");
        Guid? turnoIdInt = string.IsNullOrWhiteSpace(fila.TurnoIdIntencion) ? null : Guid.ParseExact(fila.TurnoIdIntencion, "D");
        Guid? solicitanteIdInt = string.IsNullOrWhiteSpace(fila.SolicitanteIdIntencion) ? null : Guid.ParseExact(fila.SolicitanteIdIntencion, "D");
        DateOnly? fechaInt = string.IsNullOrWhiteSpace(fila.FechaOperativaIntencion)
            ? null
            : DateOnly.ParseExact(fila.FechaOperativaIntencion, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return new SolicitudAprobacionDesembolsoContexto(
            fila.SolicitudAprobacionId,
            fila.Operacion,
            fila.Tabla,
            fila.RegistroId,
            fila.SolicitanteId,
            aprobadorId,
            fila.Estado,
            intencionId,
            fila.TipoOperacionIntencion,
            cuentaIdInt,
            fila.MontoCentavosIntencion,
            turnoIdInt,
            fechaInt,
            solicitanteIdInt,
            fila.HuellaIntencion,
            fila.Consumida != 0L);
    }

    private static BloqueoAhorro MapearBloqueo(FilaBloqueo fila)
    {
        var tipo = BloqueoAhorro.ParsearTipo(fila.TipoTexto);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de bloqueo no reconocido en aho_bloqueo_ahorro: {fila.TipoTexto}");
        }

        var estado = BloqueoAhorro.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado de bloqueo no reconocido en aho_bloqueo_ahorro: {fila.EstadoTexto}");
        }

        Guid? cuentaId = string.IsNullOrWhiteSpace(fila.CuentaAhorroIdTexto)
            ? null
            : Guid.ParseExact(fila.CuentaAhorroIdTexto, "D");

        Guid? creditoId = string.IsNullOrWhiteSpace(fila.CreditoIdTexto)
            ? null
            : Guid.ParseExact(fila.CreditoIdTexto, "D");

        DateOnly? hasta = string.IsNullOrWhiteSpace(fila.HastaTexto)
            ? null
            : DateOnly.ParseExact(fila.HastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        DateTimeOffset? recibida = string.IsNullOrWhiteSpace(fila.OrdenRecibidaEnTexto)
            ? null
            : DateTimeOffset.Parse(fila.OrdenRecibidaEnTexto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        return BloqueoAhorro.Reconstruir(
            fila.BloqueoId,
            cuentaId,
            tipo.Valor,
            creditoId,
            Dinero.DeCentavos(fila.ValorCentavos),
            fila.Desde,
            hasta,
            estado.Valor,
            fila.OrdenNumero,
            fila.OrdenAutoridad,
            recibida,
            fila.RatificacionNumero,
            fila.LevantamientoNumero);
    }

    private sealed record FilaDesembolso(
        Guid DesembolsoId,
        Guid CreditoId,
        Guid TransaccionId,
        Guid CuentaAhorroId,
        long ValorBrutoCentavos,
        long? PctRetencionReservaMillonesimas,
        long ValorRetenidoReservaCentavos,
        long MontoAdicionalNovacionCentavos,
        long OtrosDescuentosCentavos,
        long ValorNetoCentavos,
        DateOnly Fecha);

    private sealed record FilaReglaDobleFirma(
        long RequiereDobleFirma,
        long MontoDobleFirmaCentavos);

    private sealed record FilaBloqueo(
        Guid BloqueoId,
        string? CuentaAhorroIdTexto,
        string TipoTexto,
        string? CreditoIdTexto,
        long ValorCentavos,
        DateOnly Desde,
        string? HastaTexto,
        string EstadoTexto,
        string? OrdenNumero,
        string? OrdenAutoridad,
        string? OrdenRecibidaEnTexto,
        string? RatificacionNumero,
        string? LevantamientoNumero);

    private sealed class FilaSolicitudAprobacion
    {
        public Guid SolicitudAprobacionId { get; init; }
        public string Operacion { get; init; } = string.Empty;
        public string Tabla { get; init; } = string.Empty;
        public string RegistroId { get; init; } = string.Empty;
        public Guid SolicitanteId { get; init; }
        public string? AprobadorId { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? IntencionFinancieraId { get; init; }
        public string? TipoOperacionIntencion { get; init; }
        public string? CuentaIdIntencion { get; init; }
        public long? MontoCentavosIntencion { get; init; }
        public string? TurnoIdIntencion { get; init; }
        public string? FechaOperativaIntencion { get; init; }
        public string? SolicitanteIdIntencion { get; init; }
        public string? HuellaIntencion { get; init; }
        public long Consumida { get; init; }
    }
}
