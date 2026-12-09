using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;

/// <summary>
/// Repositorio SQL directo con Dapper para cobranza, diferimiento extraordinario y precancelación
/// (<c>cre_gestion_cobranza</c>, <c>cre_credito_alivio</c>, <c>cre_cancelacion_anticipada</c>,
/// <c>cre_cuota_credito</c>, <c>cre_credito</c>, <c>aho_bloqueo_ahorro</c>;
/// <c>SCRUM-94</c>, <c>SCRUM-95</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CobranzaRepositorio : ICobranzaRepositorio
{
    private const string SqlListarCreditosEnMora = """
        SELECT c.credito_id AS CreditoId,
               c.numero_operacion AS NumeroOperacion,
               c.socio_id AS SocioId,
               s.numero_socio AS NumeroSocio,
               CASE
                   WHEN p.tipo_persona = 'J' AND p.razon_social IS NOT NULL THEN p.razon_social
                   ELSE trim(p.nombres || ' ' || COALESCE(p.apellidos, ''))
               END AS NombreSocio,
               c.saldo_capital AS SaldoCapitalCentavos,
               SUM(CASE WHEN q.capital > q.capital_pagado THEN q.capital - q.capital_pagado ELSE 0 END) AS CapitalVencidoCentavos,
               CAST(julianday(@fechaCorte) - julianday(MIN(q.vencimiento)) AS INTEGER) AS DiasMora,
               COUNT(q.cuota_id) AS CuotasVencidas,
               c.estado_cartera AS EstadoCartera,
               MIN(q.vencimiento) AS FechaVencimientoMasAntiguaTexto
        FROM cre_credito c
        JOIN per_socio s ON s.socio_id = c.socio_id
        JOIN per_persona p ON p.persona_id = s.persona_id
        JOIN cre_cuota_credito q ON q.credito_id = c.credito_id
        WHERE c.estado = 'VIGENTE'
          AND q.estado <> 'PAGADA'
          AND q.vencimiento < @fechaCorte
          AND (q.capital > q.capital_pagado OR q.interes > q.interes_pagado)
        GROUP BY c.credito_id, c.numero_operacion, c.socio_id, s.numero_socio, p.tipo_persona, p.razon_social, p.nombres, p.apellidos, c.saldo_capital, c.estado_cartera
        ORDER BY DiasMora DESC, c.numero_operacion ASC;
        """;

    private const string SqlListarGestionesPorCredito = """
        SELECT gestion_id AS GestionId,
               credito_id AS CreditoId,
               etapa AS EtapaTexto,
               fecha AS Fecha,
               medio AS MedioTexto,
               resultado AS ResultadoTexto,
               compromiso_pago AS CompromisoPagoTexto,
               numero_juicio AS NumeroJuicio,
               gestor_id AS GestorId
        FROM cre_gestion_cobranza
        WHERE credito_id = @creditoId
        ORDER BY fecha DESC, rowid DESC;
        """;

    private const string SqlInsertarGestion = """
        INSERT INTO cre_gestion_cobranza (
            gestion_id, credito_id, etapa, fecha, medio, resultado,
            compromiso_pago, numero_juicio, gestor_id
        ) VALUES (
            @gestionId, @creditoId, @etapa, @fecha, @medio, @resultado,
            @compromisoPago, @numeroJuicio, @gestorId
        );
        """;

    private const string SqlDeudorTieneDiferimiento = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cre_credito_alivio a
            JOIN cre_credito c ON c.credito_id = a.credito_id
            WHERE c.socio_id = @socioId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExisteResolucion = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM gob_resolucion_organo
            WHERE resolucion_id = @resolucionId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExisteArchivoDigital = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cmp_archivo_digital
            WHERE archivo_id = @archivoId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertarCreditoAlivio = """
        INSERT INTO cre_credito_alivio (
            credito_id, medida_id, periodo_gracia, numero_periodos_gracia,
            condonacion_interes, condonacion_mora, condonacion_gastos_legales,
            condonacion_demanda_judicial, resolucion_id, archivo_id
        ) VALUES (
            @creditoId, @medidaId, @periodoGracia, @numeroPeriodosGracia,
            @condonacionInteres, @condonacionMora, @condonacionGastosLegales,
            @condonacionDemandaJudicial, @resolucionId, @archivoId
        );
        """;

    private const string SqlActualizarVencimientoCuota = """
        UPDATE cre_cuota_credito
        SET vencimiento = @nuevoVencimiento
        WHERE cuota_id = @cuotaId;
        """;

    private const string SqlActualizarFechaVencimientoCredito = """
        UPDATE cre_credito
        SET fecha_vencimiento = @nuevaFechaVencimiento
        WHERE credito_id = @creditoId;
        """;

    private const string SqlInsertarCancelacionAnticipada = """
        INSERT INTO cre_cancelacion_anticipada (
            precancelacion_id, credito_id, fecha, capital_pagado, total, recalculo
        ) VALUES (
            @precancelacionId, @creditoId, @fecha, @capitalPagado, @total, @recalculo
        );
        """;

    private const string SqlActualizarCuotaRecalculada = """
        UPDATE cre_cuota_credito
        SET vencimiento = @vencimiento,
            capital = @capital,
            interes = @interes,
            capital_pagado = @capitalPagado,
            interes_pagado = @interesPagado,
            estado = @estado
        WHERE cuota_id = @cuotaId;
        """;

    private const string SqlActualizarCreditoTrasPrecancelacion = """
        UPDATE cre_credito
        SET saldo_capital = @saldoCapital,
            capital_vencido = @capitalVencido,
            interes_devengado = @interesDevengado,
            dias_mora = @diasMora,
            estado_cartera = @estadoCartera,
            estado = @estado,
            fecha_vencimiento = @fechaVencimiento
        WHERE credito_id = @creditoId;
        """;

    private const string SqlListarBloqueosCreditoVigentes = """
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
          AND b.tipo IN ('GARANTE', 'ENCAJE_CREDITO')
          AND b.estado = 'VIGENTE'
          AND b.hasta IS NULL
        ORDER BY b.desde ASC, b.rowid ASC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public CobranzaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<CreditoEnMoraDatos>> ListarCreditosEnMora(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCreditoEnMora>(
            transaccion,
            SqlListarCreditosEnMora,
            new { fechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
            ct).ConfigureAwait(false);

        return filas
            .Select(static f => new CreditoEnMoraDatos(
                f.CreditoId,
                f.NumeroOperacion,
                f.SocioId,
                f.NumeroSocio,
                f.NombreSocio,
                f.SaldoCapitalCentavos,
                f.CapitalVencidoCentavos,
                checked((int)Math.Max(0L, f.DiasMora)),
                checked((int)f.CuotasVencidas),
                f.EstadoCartera,
                DateOnly.ParseExact(f.FechaVencimientoMasAntiguaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture)))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GestionCobranza>> ListarGestionesPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaGestion>(
            transaccion,
            SqlListarGestionesPorCredito,
            new { creditoId },
            ct).ConfigureAwait(false);

        return filas.Select(MapearGestion).ToArray();
    }

    /// <inheritdoc />
    public Task InsertarGestion(
        ITransaccionUnidadDeTrabajo transaccion,
        GestionCobranza gestion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(gestion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarGestion,
            new
            {
                gestionId = gestion.GestionId,
                creditoId = gestion.CreditoId,
                etapa = gestion.EtapaComoTexto(),
                fecha = gestion.Fecha,
                medio = gestion.MedioComoTexto(),
                resultado = gestion.ResultadoComoTexto(),
                compromisoPago = gestion.CompromisoPago,
                numeroJuicio = gestion.NumeroJuicio,
                gestorId = gestion.GestorId,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> DeudorTieneDiferimientoRegistrado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlDeudorTieneDiferimiento,
            new { socioId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteResolucionOrgano(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteResolucion,
            new { resolucionId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteArchivoDigital,
            new { archivoId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public Task InsertarCreditoAlivio(
        ITransaccionUnidadDeTrabajo transaccion,
        AlivioDiferimientoCredito alivio,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(alivio);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarCreditoAlivio,
            new
            {
                creditoId = alivio.CreditoId,
                medidaId = alivio.MedidaId,
                periodoGracia = alivio.PeriodoGraciaComoTexto(),
                numeroPeriodosGracia = alivio.NumeroPeriodosGracia,
                condonacionInteres = alivio.CondonacionInteres.Centavos,
                condonacionMora = alivio.CondonacionMora.Centavos,
                condonacionGastosLegales = alivio.CondonacionGastosLegales.Centavos,
                condonacionDemandaJudicial = alivio.CondonacionDemandaJudicial.Centavos,
                resolucionId = alivio.ResolucionId,
                archivoId = alivio.ArchivoId,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task TrasladarVencimientoCuotas(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        IReadOnlyList<CuotaDiferida> cuotasDiferidas,
        DateOnly nuevaFechaVencimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuotasDiferidas);

        foreach (var cuota in cuotasDiferidas)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlActualizarVencimientoCuota,
                new
                {
                    cuotaId = cuota.CuotaId,
                    nuevoVencimiento = cuota.NuevoVencimiento,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarFechaVencimientoCredito,
            new
            {
                creditoId,
                nuevaFechaVencimiento,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task InsertarCancelacionAnticipada(
        ITransaccionUnidadDeTrabajo transaccion,
        CancelacionAnticipada cancelacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cancelacion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarCancelacionAnticipada,
            new
            {
                precancelacionId = cancelacion.PrecancelacionId,
                creditoId = cancelacion.CreditoId,
                fecha = cancelacion.Fecha,
                capitalPagado = cancelacion.CapitalPagado.Centavos,
                total = cancelacion.Total ? 1 : 0,
                recalculo = cancelacion.RecalculoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task ActualizarCuotasRecalculadas(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CuotaRecalculadaPrecancelacion> cuotas,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuotas);

        foreach (var cuota in cuotas)
        {
            var estadoTexto = cuota.Estado switch
            {
                Dominio.Credito.EstadoCuotaCredito.Pendiente => "PENDIENTE",
                Dominio.Credito.EstadoCuotaCredito.Parcial => "PARCIAL",
                Dominio.Credito.EstadoCuotaCredito.Pagada => "PAGADA",
                Dominio.Credito.EstadoCuotaCredito.Vencida => "VENCIDA",
                _ => throw new InvalidOperationException("Estado de cuota no soportado."),
            };

            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlActualizarCuotaRecalculada,
                new
                {
                    cuotaId = cuota.CuotaId,
                    vencimiento = cuota.Vencimiento,
                    capital = cuota.Capital.Centavos,
                    interes = cuota.Interes.Centavos,
                    capitalPagado = cuota.CapitalPagado.Centavos,
                    interesPagado = cuota.InteresPagado.Centavos,
                    estado = estadoTexto,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task ActualizarCreditoTrasPrecancelacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        long saldoCapitalCentavos,
        long capitalVencidoCentavos,
        long interesDevengadoCentavos,
        int diasMora,
        string estadoCartera,
        string estado,
        DateOnly fechaVencimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarCreditoTrasPrecancelacion,
            new
            {
                creditoId,
                saldoCapital = saldoCapitalCentavos,
                capitalVencido = capitalVencidoCentavos,
                interesDevengado = interesDevengadoCentavos,
                diasMora,
                estadoCartera,
                estado,
                fechaVencimiento,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BloqueoAhorro>> ListarBloqueosCreditoVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaBloqueo>(
            transaccion,
            SqlListarBloqueosCreditoVigentes,
            new { creditoId },
            ct).ConfigureAwait(false);

        return filas.Select(MapearBloqueo).ToArray();
    }

    private static GestionCobranza MapearGestion(FilaGestion fila)
    {
        var etapaRes = GestionCobranza.ParsearEtapa(fila.EtapaTexto);
        var medioRes = GestionCobranza.ParsearMedio(fila.MedioTexto);
        var resultadoRes = GestionCobranza.ParsearResultado(fila.ResultadoTexto);

        if (etapaRes.EsFallo || medioRes.EsFallo || resultadoRes.EsFallo)
        {
            throw new InvalidOperationException($"Registro de gestión de cobranza '{fila.GestionId:D}' inválido en base.");
        }

        return GestionCobranza.Reconstruir(
            fila.GestionId,
            fila.CreditoId,
            etapaRes.Valor,
            fila.Fecha,
            medioRes.Valor,
            resultadoRes.Valor,
            ParsearFechaOpcional(fila.CompromisoPagoTexto),
            fila.NumeroJuicio,
            fila.GestorId);
    }

    private static BloqueoAhorro MapearBloqueo(FilaBloqueo fila)
    {
        var tipoRes = BloqueoAhorro.ParsearTipo(fila.TipoTexto);
        var estadoRes = BloqueoAhorro.ParsearEstado(fila.EstadoTexto);
        if (tipoRes.EsFallo || estadoRes.EsFallo)
        {
            throw new InvalidOperationException($"Bloqueo de ahorro '{fila.BloqueoId:D}' inválido en base.");
        }

        return BloqueoAhorro.Reconstruir(
            fila.BloqueoId,
            ParsearGuidOpcional(fila.CuentaAhorroIdTexto),
            tipoRes.Valor,
            ParsearGuidOpcional(fila.CreditoIdTexto),
            Dinero.DeCentavos(fila.ValorCentavos),
            fila.Desde,
            ParsearFechaOpcional(fila.HastaTexto),
            estadoRes.Valor,
            fila.OrdenNumero,
            fila.OrdenAutoridad,
            ParsearFechaHoraOpcional(fila.OrdenRecibidaEnTexto),
            fila.RatificacionNumero,
            fila.LevantamientoNumero);
    }

    private static Guid? ParsearGuidOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : Guid.ParseExact(texto, "D");

    private static DateOnly? ParsearFechaOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset? ParsearFechaHoraOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : DateTimeOffset.Parse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private sealed class FilaCreditoEnMora
    {
        public Guid CreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SocioId { get; init; }
        public string NumeroSocio { get; init; } = string.Empty;
        public string NombreSocio { get; init; } = string.Empty;
        public long SaldoCapitalCentavos { get; init; }
        public long CapitalVencidoCentavos { get; init; }
        public long DiasMora { get; init; }
        public long CuotasVencidas { get; init; }
        public string EstadoCartera { get; init; } = string.Empty;
        public string FechaVencimientoMasAntiguaTexto { get; init; } = string.Empty;
    }

    private sealed class FilaGestion
    {
        public Guid GestionId { get; init; }
        public Guid CreditoId { get; init; }
        public string EtapaTexto { get; init; } = string.Empty;
        public DateOnly Fecha { get; init; }
        public string MedioTexto { get; init; } = string.Empty;
        public string ResultadoTexto { get; init; } = string.Empty;
        public string? CompromisoPagoTexto { get; init; }
        public string? NumeroJuicio { get; init; }
        public Guid GestorId { get; init; }
    }

    private sealed class FilaBloqueo
    {
        public Guid BloqueoId { get; init; }
        public string? CuentaAhorroIdTexto { get; init; }
        public string TipoTexto { get; init; } = string.Empty;
        public string? CreditoIdTexto { get; init; }
        public long ValorCentavos { get; init; }
        public DateOnly Desde { get; init; }
        public string? HastaTexto { get; init; }
        public string EstadoTexto { get; init; } = string.Empty;
        public string? OrdenNumero { get; init; }
        public string? OrdenAutoridad { get; init; }
        public string? OrdenRecibidaEnTexto { get; init; }
        public string? RatificacionNumero { get; init; }
        public string? LevantamientoNumero { get; init; }
    }
}
