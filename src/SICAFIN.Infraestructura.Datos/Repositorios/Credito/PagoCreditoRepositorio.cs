using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para el cobro de cuotas de crédito en ventanilla
/// (<c>cre_pago_credito</c>, <c>cre_pago_detalle</c>, <c>cre_cargo_credito</c>,
/// <c>cre_cuota_credito</c>, <c>cre_credito</c>).
/// </summary>
public sealed class PagoCreditoRepositorio : IPagoCreditoRepositorio
{
    private const string SqlObtenerTitular = """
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
        WHERE s.socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlObtenerSegmentoProducto = """
        SELECT segmento_id
        FROM cre_producto_credito
        WHERE producto_id = @productoId
        LIMIT 1;
        """;

    private const string SqlObtenerCanalPorCodigo = """
        SELECT canal_id AS CanalId,
               codigo AS Codigo
        FROM cre_canal_pago
        WHERE UPPER(TRIM(codigo)) = UPPER(TRIM(@codigo))
        LIMIT 1;
        """;

    private const string SqlListarOrdenImputacion = """
        SELECT producto_id AS ProductoId,
               canal_id AS CanalId,
               componente AS Componente,
               orden AS Orden
        FROM cre_orden_imputacion
        WHERE producto_id = @productoId
          AND canal_id = @canalId
        ORDER BY orden ASC, componente ASC;
        """;

    private const string SqlListarCargosCredito = """
        SELECT cc.cargo_id AS CargoId,
               cc.cuota_id AS CuotaId,
               cc.base_capital_vencido AS BaseCapitalVencidoCentavos,
               cc.valor AS ValorCentavos,
               cc.pagado AS PagadoCentavos,
               cc.condonado AS CondonadoCentavos,
               cc.resolucion_id AS ResolucionId
        FROM cre_cargo_credito cc
        JOIN cre_cuota_credito q ON q.cuota_id = cc.cuota_id
        WHERE q.credito_id = @creditoId
          AND cc.tipo = 'MORA'
        ORDER BY q.numero ASC, cc.cargo_id ASC;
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

    private const string SqlInsertarCargo = """
        INSERT INTO cre_cargo_credito (
            cargo_id, cuota_id, tipo, base_capital_vencido, valor, pagado, condonado, resolucion_id
        ) VALUES (
            @cargoId, @cuotaId, 'MORA', @baseCapitalVencido, @valor, @pagado, @condonado, @resolucionId
        );
        """;

    private const string SqlActualizarCargoPagado = """
        UPDATE cre_cargo_credito
        SET pagado = @pagado
        WHERE cargo_id = @cargoId;
        """;

    private const string SqlActualizarCuotaPagada = """
        UPDATE cre_cuota_credito
        SET capital_pagado = @capitalPagado,
            interes_pagado = @interesPagado,
            estado = @estado
        WHERE cuota_id = @cuotaId;
        """;

    private const string SqlActualizarCreditoTrasPago = """
        UPDATE cre_credito
        SET interes_devengado = @interesDevengado,
            saldo_capital = @saldoCapital,
            capital_vencido = @capitalVencido,
            dias_mora = @diasMora,
            estado_cartera = @estadoCartera,
            estado = @estado
        WHERE credito_id = @creditoId;
        """;

    private const string SqlInsertarPago = """
        INSERT INTO cre_pago_credito (
            pago_id, transaccion_id, credito_id, canal_id, valor
        ) VALUES (
            @pagoId, @transaccionId, @creditoId, @canalId, @valor
        );
        """;

    private const string SqlInsertarPagoFuente = """
        INSERT INTO cre_pago_fuente (
            pago_fuente_id, pago_id, tipo_fuente, cuenta_ahorro_id, cuenta_inst_id, referencia, valor
        ) VALUES (
            @pagoFuenteId, @pagoId, @tipoFuente, @cuentaAhorroId, @cuentaInstId, @referencia, @valor
        );
        """;

    private const string SqlInsertarPagoDetalle = """
        INSERT INTO cre_pago_detalle (
            pago_detalle_id, pago_id, cuota_id, cargo_id, componente, valor
        ) VALUES (
            @pagoDetalleId, @pagoId, @cuotaId, @cargoId, @componente, @valor
        );
        """;

    private const string SqlInsertarIntencionFinanciera = """
        INSERT INTO aud_intencion_financiera (
            intencion_financiera_id, version, tipo_operacion, cuenta_id, version_producto_id,
            monto_centavos, turno_id, fecha_operativa, solicitante_id,
            payload_canonico_json, huella_intencion, creada_en
        ) VALUES (
            @intencionFinancieraId, @version, @tipoOperacion, @creditoId, @canalId,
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
               inf.cuenta_id AS CreditoIdIntencion,
               inf.version_producto_id AS CanalIdIntencion,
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

    private const string SqlIncrementarSaldoSistemaTurno = """
        UPDATE tes_turno_caja
        SET saldo_sistema = saldo_sistema + @monto
        WHERE turno_id = @turnoId
          AND estado = 'ABIERTO';
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public PagoCreditoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<SocioTitularCreditoDatos?> ObtenerTitularCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTitular>(
            transaccion,
            SqlObtenerTitular,
            new { socioId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new SocioTitularCreditoDatos(
                Guid.ParseExact(fila.SocioId, "D"),
                Guid.ParseExact(fila.PersonaId, "D"),
                fila.NumeroSocio,
                fila.Identificacion,
                fila.NombreTitular,
                fila.EstadoSocio);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerSegmentoProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlObtenerSegmentoProducto,
            new { productoId },
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<CanalPago?> ObtenerCanalPagoPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCanal>(
            transaccion,
            SqlObtenerCanalPorCodigo,
            new { codigo = codigo.Trim() },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var canal = CanalPago.Crear(fila.CanalId, fila.Codigo);
        return canal.EsExito
            ? canal.Valor
            : throw new InvalidOperationException($"Canal de pago '{fila.CanalId:D}' inválido en base de datos.");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrdenImputacion>> ListarOrdenImputacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        Guid canalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaOrden>(
            transaccion,
            SqlListarOrdenImputacion,
            new { productoId, canalId },
            ct).ConfigureAwait(false);

        var resultado = new List<OrdenImputacion>(filas.Count);
        foreach (var fila in filas)
        {
            var componente = fila.Componente switch
            {
                "MORA" => ComponentePago.Mora,
                "INTERES" => ComponentePago.Interes,
                "CAPITAL" => ComponentePago.Capital,
                _ => throw new InvalidOperationException($"Componente '{fila.Componente}' no reconocido en cre_orden_imputacion."),
            };

            var ordenRes = OrdenImputacion.Crear(fila.ProductoId, fila.CanalId, componente, checked((int)fila.Orden));
            if (ordenRes.EsFallo)
            {
                throw new InvalidOperationException(ordenRes.Error.Mensaje);
            }

            resultado.Add(ordenRes.Valor);
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CargoCredito>> ListarCargosPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCargo>(
            transaccion,
            SqlListarCargosCredito,
            new { creditoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(static f => CargoCredito.Reconstruir(
                f.CargoId,
                f.CuotaId,
                Dinero.DeCentavos(f.BaseCapitalVencidoCentavos),
                Dinero.DeCentavos(f.ValorCentavos),
                Dinero.DeCentavos(f.PagadoCentavos),
                Dinero.DeCentavos(f.CondonadoCentavos),
                f.ResolucionId))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<TipoTransaccionPagoCreditoDatos?> ObtenerTipoTransaccionPorCodigo(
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
            : new TipoTransaccionPagoCreditoDatos(
                Guid.ParseExact(fila.TipoId, "D"),
                fila.Codigo,
                fila.AfectaEfectivo == 1L,
                fila.PermitidaNorma == 1L,
                fila.RequiereDobleFirma == 1L,
                Dinero.DeCentavos(fila.MontoDobleFirmaCentavos));
    }

    /// <inheritdoc />
    public async Task InsertarCargos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CargoCredito> cargos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cargos);

        foreach (var cargo in cargos)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarCargo,
                new
                {
                    cargoId = cargo.CargoId,
                    cuotaId = cargo.CuotaId,
                    baseCapitalVencido = cargo.BaseCapitalVencido.Centavos,
                    valor = cargo.Valor.Centavos,
                    pagado = cargo.Pagado.Centavos,
                    condonado = cargo.Condonado.Centavos,
                    resolucionId = cargo.ResolucionId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task ActualizarCargosPagados(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CargoCredito> cargos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cargos);

        foreach (var cargo in cargos)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlActualizarCargoPagado,
                new
                {
                    cargoId = cargo.CargoId,
                    pagado = cargo.Pagado.Centavos,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task ActualizarCuotasPagadas(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CuotaCredito> cuotas,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuotas);

        foreach (var cuota in cuotas)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlActualizarCuotaPagada,
                new
                {
                    cuotaId = cuota.CuotaId,
                    capitalPagado = cuota.CapitalPagado.Centavos,
                    interesPagado = cuota.InteresPagado.Centavos,
                    estado = cuota.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task ActualizarCreditoTrasPago(
        ITransaccionUnidadDeTrabajo transaccion,
        Dominio.Credito.Credito credito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(credito);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarCreditoTrasPago,
            new
            {
                creditoId = credito.CreditoId,
                interesDevengado = credito.InteresDevengado.Centavos,
                saldoCapital = credito.SaldoCapital.Centavos,
                capitalVencido = credito.CapitalVencido.Centavos,
                diasMora = credito.DiasMora,
                estadoCartera = credito.EstadoCarteraComoTexto(),
                estado = credito.EstadoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task InsertarPagoYDetalles(
        ITransaccionUnidadDeTrabajo transaccion,
        PagoCredito pago,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(pago);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarPago,
            new
            {
                pagoId = pago.PagoId,
                transaccionId = pago.TransaccionId,
                creditoId = pago.CreditoId,
                canalId = pago.CanalId,
                valor = pago.Valor.Centavos,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var detalle in pago.Detalles)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarPagoDetalle,
                new
                {
                    pagoDetalleId = detalle.PagoDetalleId,
                    pagoId = detalle.PagoId,
                    cuotaId = detalle.CuotaId,
                    cargoId = detalle.CargoId,
                    componente = detalle.ComponenteComoTexto(),
                    valor = detalle.Valor.Centavos,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        foreach (var fuente in pago.Fuentes)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarPagoFuente,
                new
                {
                    pagoFuenteId = fuente.PagoFuenteId,
                    pagoId = fuente.PagoId,
                    tipoFuente = fuente.TipoComoTexto(),
                    cuentaAhorroId = fuente.CuentaAhorroId,
                    cuentaInstId = fuente.CuentaInstitucionalId,
                    referencia = fuente.Referencia,
                    valor = fuente.Valor.Centavos,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task RegistrarIntencionYSolicitudAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IntencionFinancieraPagoCreditoEntrada intencion,
        SolicitudAprobacionPagoCreditoEntrada solicitud,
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
                creditoId = intencion.CreditoId,
                canalId = intencion.CanalId,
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

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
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
    public async Task<SolicitudAprobacionPagoCreditoContexto?> ObtenerSolicitudAprobacion(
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

        return new SolicitudAprobacionPagoCreditoContexto(
            Guid.ParseExact(fila.SolicitudAprobacionId, "D"),
            fila.Operacion,
            fila.Tabla,
            fila.RegistroId,
            Guid.ParseExact(fila.SolicitanteId, "D"),
            string.IsNullOrWhiteSpace(fila.AprobadorId) ? null : Guid.ParseExact(fila.AprobadorId, "D"),
            fila.Estado,
            string.IsNullOrWhiteSpace(fila.IntencionFinancieraId) ? null : Guid.ParseExact(fila.IntencionFinancieraId, "D"),
            fila.TipoOperacionIntencion,
            string.IsNullOrWhiteSpace(fila.CreditoIdIntencion) ? null : Guid.ParseExact(fila.CreditoIdIntencion, "D"),
            string.IsNullOrWhiteSpace(fila.CanalIdIntencion) ? null : Guid.ParseExact(fila.CanalIdIntencion, "D"),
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
    public Task IncrementarSaldoSistemaTurno(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        Dinero monto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlIncrementarSaldoSistemaTurno,
            new { turnoId, monto = monto.Centavos },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task LiberarGarantiasYBloqueosPorCancelacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fechaTexto = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        const string sqlCuentasAfectadas = """
            SELECT DISTINCT cuenta_ahorro_id
            FROM aho_bloqueo_ahorro
            WHERE credito_id = @creditoId
              AND estado = 'VIGENTE'
              AND tipo IN ('ENCAJE_CREDITO', 'GARANTE')
              AND cuenta_ahorro_id IS NOT NULL;
            """;

        var cuentasAfectadas = (await transaccion.Conexion.QueryAsync<Guid>(new CommandDefinition(
            sqlCuentasAfectadas,
            new { creditoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        const string sqlLiberarBloqueos = """
            UPDATE aho_bloqueo_ahorro
            SET estado = 'LIBERADO',
                hasta = CASE WHEN @fechaTexto >= desde THEN @fechaTexto ELSE desde END
            WHERE credito_id = @creditoId
              AND estado = 'VIGENTE'
              AND tipo IN ('ENCAJE_CREDITO', 'GARANTE');
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlLiberarBloqueos,
            new { creditoId, fechaTexto },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        const string sqlRecalcularBloqueado = """
            UPDATE aho_cuenta_ahorro
            SET saldo_bloqueado = COALESCE((
                SELECT SUM(b.valor)
                FROM aho_bloqueo_ahorro b
                WHERE b.cuenta_ahorro_id = @cuentaAhorroId
                  AND b.estado = 'VIGENTE'
            ), 0)
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;

        foreach (var cuentaAhorroId in cuentasAfectadas)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                sqlRecalcularBloqueado,
                new { cuentaAhorroId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        const string sqlCerrarGarantiasReales = """
            UPDATE cre_credito_garantia
            SET hasta = CASE WHEN @fechaTexto >= desde THEN @fechaTexto ELSE desde END
            WHERE credito_id = @creditoId
              AND hasta IS NULL;
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlCerrarGarantiasReales,
            new { creditoId, fechaTexto },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaTitular
    {
        public string SocioId { get; init; } = string.Empty;
        public string PersonaId { get; init; } = string.Empty;
        public string NumeroSocio { get; init; } = string.Empty;
        public string Identificacion { get; init; } = string.Empty;
        public string NombreTitular { get; init; } = string.Empty;
        public string EstadoSocio { get; init; } = string.Empty;
    }

    private sealed class FilaCanal
    {
        public Guid CanalId { get; init; }
        public string Codigo { get; init; } = string.Empty;
    }

    private sealed class FilaOrden
    {
        public Guid ProductoId { get; init; }
        public Guid CanalId { get; init; }
        public string Componente { get; init; } = string.Empty;
        public long Orden { get; init; }
    }

    private sealed class FilaCargo
    {
        public Guid CargoId { get; init; }
        public Guid CuotaId { get; init; }
        public long BaseCapitalVencidoCentavos { get; init; }
        public long ValorCentavos { get; init; }
        public long PagadoCentavos { get; init; }
        public long CondonadoCentavos { get; init; }
        public Guid? ResolucionId { get; init; }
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
        public string? IntencionFinancieraId { get; init; }
        public string? TipoOperacionIntencion { get; init; }
        public string? CreditoIdIntencion { get; init; }
        public string? CanalIdIntencion { get; init; }
        public long? MontoCentavosIntencion { get; init; }
        public string? TurnoIdIntencion { get; init; }
        public string? FechaOperativaIntencionTexto { get; init; }
        public string? SolicitanteIdIntencion { get; init; }
        public string? HuellaIntencion { get; init; }
        public long ConsumidaEntero { get; init; }
    }
}
