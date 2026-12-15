using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para el agregado <see cref="Dominio.Credito.Credito"/>
/// (<c>cre_credito</c>, <c>cre_cuota_credito</c>, <c>cre_titulo_credito</c>,
/// <c>cre_garante_credito</c>).
/// </summary>
public sealed class CreditoRepositorio : ICreditoRepositorio
{
    private const string SqlSelectBase = """
        SELECT credito_id AS CreditoId,
               numero_operacion AS NumeroOperacion,
               solicitud_id AS SolicitudId,
               socio_id AS SocioId,
               producto_id AS ProductoId,
               monto AS MontoCentavos,
               numero_cuotas AS NumeroCuotas,
               periodicidad_pago AS PeriodicidadPago,
               tipo_origen AS TipoOrigen,
               financiamiento_id AS FinanciamientoId,
               origen_operacion AS OrigenOperacion,
               tipo_operacion AS TipoOperacion,
               condicion_mujer_emprendedora AS CondicionMujerEmprendedora,
               destino_financiero AS DestinoFinanciero,
               actividad_destino AS ActividadDestino,
               parroquia_destino_id AS ParroquiaDestinoId,
               causal_vinculacion AS CausalVinculacion,
               clase_garantia AS ClaseGarantia,
               fecha_concesion AS FechaConcesion,
               fecha_vencimiento AS FechaVencimiento,
               tasa_nominal_anual AS TasaNominalAnualMillonesimas,
               tasa_efectiva_anual AS TasaEfectivaAnualMillonesimas,
               fecha_desembolso AS FechaDesembolso,
               tasa_maxima_aplicada AS TasaMaximaAplicadaMillonesimas,
               interes_devengado AS InteresDevengadoCentavos,
               interes_en_suspenso AS InteresEnSuspensoCentavos,
               saldo_capital AS SaldoCapitalCentavos,
               capital_vencido AS CapitalVencidoCentavos,
               dias_mora AS DiasMora,
               estado_cartera AS EstadoCartera,
               estado AS Estado
        FROM cre_credito
        """;

    private const string SqlExisteParaSolicitud = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cre_credito
            WHERE solicitud_id = @solicitudId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExisteNumeroOperacion = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cre_credito
            WHERE numero_operacion = @numeroOperacion
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExisteParroquia = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM reg_parroquia
            WHERE parroquia_id = @parroquiaId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExistenSociosActivos = """
        SELECT COUNT(*)
        FROM per_socio
        WHERE socio_id IN @ids
          AND estado = 'ACTIVO';
        """;

    private const string SqlExisteArchivoDigital = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cmp_archivo_digital
            WHERE archivo_id = @archivoId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertarCredito = """
        INSERT INTO cre_credito (
            credito_id, numero_operacion, solicitud_id, socio_id, producto_id,
            monto, numero_cuotas, periodicidad_pago, tipo_origen, financiamiento_id,
            origen_operacion, tipo_operacion, condicion_mujer_emprendedora,
            destino_financiero, actividad_destino, parroquia_destino_id,
            causal_vinculacion, clase_garantia, fecha_concesion, fecha_vencimiento,
            tasa_nominal_anual, tasa_efectiva_anual, fecha_desembolso, tasa_maxima_aplicada,
            interes_devengado, interes_en_suspenso, saldo_capital, capital_vencido,
            dias_mora, estado_cartera, estado
        ) VALUES (
            @creditoId, @numeroOperacion, @solicitudId, @socioId, @productoId,
            @monto, @numeroCuotas, @periodicidadPago, @tipoOrigen, @financiamientoId,
            @origenOperacion, @tipoOperacion, @condicionMujerEmprendedora,
            @destinoFinanciero, @actividadDestino, @parroquiaDestinoId,
            @causalVinculacion, @claseGarantia, @fechaConcesion, @fechaVencimiento,
            @tasaNominalAnual, @tasaEfectivaAnual, @fechaDesembolso, @tasaMaximaAplicada,
            @interesDevengado, @interesEnSuspenso, @saldoCapital, @capitalVencido,
            @diasMora, @estadoCartera, @estado
        );
        """;

    private const string SqlInsertarCuota = """
        INSERT INTO cre_cuota_credito (
            cuota_id, credito_id, numero, vencimiento, capital, interes,
            capital_pagado, interes_pagado, estado
        ) VALUES (
            @cuotaId, @creditoId, @numero, @vencimiento, @capital, @interes,
            @capitalPagado, @interesPagado, @estado
        );
        """;

    private const string SqlInsertarTitulo = """
        INSERT INTO cre_titulo_credito (
            titulo_id, credito_id, tipo, numero, fecha_suscripcion, custodio, archivo_id, fecha_devolucion
        ) VALUES (
            @tituloId, @creditoId, @tipo, @numero, @fechaSuscripcion, @custodio, @archivoId, @fechaDevolucion
        );
        """;

    private const string SqlInsertarGarante = """
        INSERT INTO cre_garante_credito (
            garante_id, credito_id, socio_garante_id, pct_bloqueo
        ) VALUES (
            @garanteId, @creditoId, @socioGaranteId, @pctBloqueo
        );
        """;

    private const string SqlListarCuotas = """
        SELECT cuota_id AS CuotaId,
               credito_id AS CreditoId,
               numero AS Numero,
               vencimiento AS Vencimiento,
               capital AS CapitalCentavos,
               interes AS InteresCentavos,
               capital_pagado AS CapitalPagadoCentavos,
               interes_pagado AS InteresPagadoCentavos,
               estado AS Estado
        FROM cre_cuota_credito
        WHERE credito_id = @creditoId
        ORDER BY numero ASC;
        """;

    private const string SqlObtenerTitulo = """
        SELECT titulo_id AS TituloId,
               credito_id AS CreditoId,
               tipo AS Tipo,
               numero AS Numero,
               fecha_suscripcion AS FechaSuscripcion,
               custodio AS Custodio,
               archivo_id AS ArchivoId,
               fecha_devolucion AS FechaDevolucion
        FROM cre_titulo_credito
        WHERE credito_id = @creditoId
        LIMIT 1;
        """;

    private const string SqlListarGarantes = """
        SELECT garante_id AS GaranteId,
               credito_id AS CreditoId,
               socio_garante_id AS SocioGaranteId,
               pct_bloqueo AS PctBloqueoMillonesimas
        FROM cre_garante_credito
        WHERE credito_id = @creditoId
        ORDER BY garante_id ASC;
        """;

    private const string SqlActualizarEstadoDesembolso = """
        UPDATE cre_credito
        SET fecha_desembolso = @fechaDesembolso,
            tasa_efectiva_anual = @tasaEfectivaAnual,
            tasa_maxima_aplicada = @tasaMaximaAplicada,
            saldo_capital = @saldoCapital,
            estado = @estado
        WHERE credito_id = @creditoId;
        """;

    private const string SqlActualizarEstadoAnulado = """
        UPDATE cre_credito
        SET saldo_capital = 0,
            interes_devengado = 0,
            capital_vencido = 0,
            estado = @estado
        WHERE credito_id = @creditoId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores de tipo SQLite.</summary>
    public CreditoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<bool> ExisteCreditoParaSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteParaSolicitud,
            new { solicitudId },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteNumeroOperacion(
        ITransaccionUnidadDeTrabajo transaccion,
        string numeroOperacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteNumeroOperacion,
            new { numeroOperacion },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteParroquia(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteParroquia,
            new { parroquiaId },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public async Task<bool> ExistenSociosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyCollection<Guid> socioIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(socioIds);

        var unicos = socioIds.Where(static id => id != Guid.Empty).Distinct().ToArray();
        if (unicos.Length == 0)
        {
            return true;
        }

        var encontrados = await transaccion.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
            SqlExistenSociosActivos,
            new { ids = unicos.Select(static id => id.ToString("D")).ToArray() },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return encontrados == unicos.Length;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteArchivoDigital,
            new { archivoId },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public async Task<Dominio.Credito.Credito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = $"{SqlSelectBase}\nWHERE credito_id = @creditoId\nLIMIT 1;";
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCredito>(
            transaccion,
            sql,
            new { creditoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await MaterializarAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Dominio.Credito.Credito?> ObtenerPorSolicitudId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = $"{SqlSelectBase}\nWHERE solicitud_id = @solicitudId\nLIMIT 1;";
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCredito>(
            transaccion,
            sql,
            new { solicitudId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await MaterializarAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Dominio.Credito.Credito?> ObtenerPorNumeroOperacion(
        ITransaccionUnidadDeTrabajo transaccion,
        string numeroOperacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroOperacion);

        const string sql = $"{SqlSelectBase}\nWHERE numero_operacion = @numeroOperacion\nLIMIT 1;";
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCredito>(
            transaccion,
            sql,
            new { numeroOperacion = numeroOperacion.Trim() },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : await MaterializarAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Dominio.Credito.Credito credito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(credito);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarCredito,
            new
            {
                creditoId = credito.CreditoId,
                numeroOperacion = credito.NumeroOperacion,
                solicitudId = credito.SolicitudId,
                socioId = credito.SocioId,
                productoId = credito.ProductoId,
                monto = credito.Monto.Centavos,
                numeroCuotas = credito.NumeroCuotas,
                periodicidadPago = credito.PeriodicidadPago,
                tipoOrigen = credito.TipoOrigenComoTexto(),
                financiamientoId = credito.FinanciamientoId,
                origenOperacion = credito.OrigenOperacion,
                tipoOperacion = credito.TipoOperacion,
                condicionMujerEmprendedora = credito.CondicionMujerEmprendedora,
                destinoFinanciero = credito.DestinoFinanciero,
                actividadDestino = credito.ActividadDestino,
                parroquiaDestinoId = credito.ParroquiaDestinoId,
                causalVinculacion = credito.CausalVinculacion,
                claseGarantia = credito.ClaseGarantia,
                fechaConcesion = credito.FechaConcesion,
                fechaVencimiento = credito.FechaVencimiento,
                tasaNominalAnual = credito.TasaNominalAnual.Millonesimas,
                tasaEfectivaAnual = credito.TasaEfectivaAnual.Millonesimas,
                fechaDesembolso = credito.FechaDesembolso,
                tasaMaximaAplicada = credito.TasaMaximaAplicada?.Millonesimas,
                interesDevengado = credito.InteresDevengado.Centavos,
                interesEnSuspenso = credito.InteresEnSuspenso.Centavos,
                saldoCapital = credito.SaldoCapital.Centavos,
                capitalVencido = credito.CapitalVencido.Centavos,
                diasMora = credito.DiasMora,
                estadoCartera = credito.EstadoCarteraComoTexto(),
                estado = credito.EstadoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var cuota in credito.Cuotas)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarCuota,
                new
                {
                    cuotaId = cuota.CuotaId,
                    creditoId = cuota.CreditoId,
                    numero = cuota.Numero,
                    vencimiento = cuota.Vencimiento,
                    capital = cuota.Capital.Centavos,
                    interes = cuota.Interes.Centavos,
                    capitalPagado = cuota.CapitalPagado.Centavos,
                    interesPagado = cuota.InteresPagado.Centavos,
                    estado = cuota.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        var titulo = credito.TituloEnCustodia;
        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarTitulo,
            new
            {
                tituloId = titulo.TituloId,
                creditoId = titulo.CreditoId,
                tipo = titulo.TipoComoTexto(),
                numero = titulo.Numero,
                fechaSuscripcion = titulo.FechaSuscripcion,
                custodio = titulo.Custodio,
                archivoId = titulo.ArchivoId,
                fechaDevolucion = titulo.FechaDevolucion,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var garante in credito.Garantes)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarGarante,
                new
                {
                    garanteId = garante.GaranteId,
                    creditoId = garante.CreditoId,
                    socioGaranteId = garante.SocioGaranteId,
                    pctBloqueo = garante.PctBloqueo.Millonesimas,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task ActualizarEstadoDesembolso(
        ITransaccionUnidadDeTrabajo transaccion,
        Dominio.Credito.Credito credito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(credito);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarEstadoDesembolso,
            new
            {
                creditoId = credito.CreditoId,
                fechaDesembolso = credito.FechaDesembolso,
                tasaEfectivaAnual = credito.TasaEfectivaAnual.Millonesimas,
                tasaMaximaAplicada = credito.TasaMaximaAplicada?.Millonesimas,
                saldoCapital = credito.SaldoCapital.Centavos,
                estado = credito.EstadoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarEstadoAnulado(
        ITransaccionUnidadDeTrabajo transaccion,
        Dominio.Credito.Credito credito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(credito);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarEstadoAnulado,
            new
            {
                creditoId = credito.CreditoId,
                estado = credito.EstadoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private static async Task<Dominio.Credito.Credito> MaterializarAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        FilaCredito fila,
        CancellationToken ct)
    {
        var filasCuotas = (await ConsultaSql.ConsultarEnTransaccion<FilaCuota>(
            transaccion,
            SqlListarCuotas,
            new { creditoId = fila.CreditoId },
            ct).ConfigureAwait(false)).ToArray();

        var saldo = fila.MontoCentavos;
        var fechaAnterior = fila.FechaConcesion;
        var cuotas = new List<CuotaCredito>(filasCuotas.Length);
        foreach (var c in filasCuotas)
        {
            saldo -= c.CapitalCentavos;
            var dias = Math.Max(1, c.Vencimiento.DayNumber - fechaAnterior.DayNumber);
            fechaAnterior = c.Vencimiento;
            var estadoCuota = CuotaCredito.ParsearEstado(c.Estado);
            cuotas.Add(CuotaCredito.Reconstruir(
                c.CuotaId,
                c.CreditoId,
                checked((int)c.Numero),
                c.Vencimiento,
                dias,
                Dinero.DeCentavos(c.CapitalCentavos),
                Dinero.DeCentavos(c.InteresCentavos),
                Dinero.DeCentavos(c.CapitalPagadoCentavos),
                Dinero.DeCentavos(c.InteresPagadoCentavos),
                Dinero.DeCentavos(Math.Max(0L, saldo)),
                estadoCuota.EsExito ? estadoCuota.Valor : EstadoCuotaCredito.Pendiente));
        }

        var filaTitulo = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTitulo>(
            transaccion,
            SqlObtenerTitulo,
            new { creditoId = fila.CreditoId },
            ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"El crédito {fila.CreditoId} no tiene título en custodia.");

        var tipoTitulo = TituloCredito.ParsearTipo(filaTitulo.Tipo);
        var titulo = TituloCredito.Reconstruir(
            filaTitulo.TituloId,
            filaTitulo.CreditoId,
            tipoTitulo.EsExito ? tipoTitulo.Valor : TipoTituloCredito.Pagare,
            filaTitulo.Numero,
            filaTitulo.FechaSuscripcion,
            filaTitulo.Custodio,
            filaTitulo.ArchivoId,
            filaTitulo.FechaDevolucion);

        var garantes = (await ConsultaSql.ConsultarEnTransaccion<FilaGarante>(
            transaccion,
            SqlListarGarantes,
            new { creditoId = fila.CreditoId },
            ct).ConfigureAwait(false))
            .Select(static g => GaranteCredito.Reconstruir(
                g.GaranteId,
                g.CreditoId,
                g.SocioGaranteId,
                Tasa.DeMillonesimas(g.PctBloqueoMillonesimas)))
            .ToArray();

        var tipoOrigen = Dominio.Credito.Credito.ParsearTipoOrigen(fila.TipoOrigen);
        var estadoCartera = Dominio.Credito.Credito.ParsearEstadoCartera(fila.EstadoCartera);
        var estado = Dominio.Credito.Credito.ParsearEstado(fila.Estado);

        return Dominio.Credito.Credito.Reconstruir(
            fila.CreditoId,
            fila.NumeroOperacion,
            fila.SolicitudId,
            fila.SocioId,
            fila.ProductoId,
            Dinero.DeCentavos(fila.MontoCentavos),
            checked((int)fila.NumeroCuotas),
            fila.PeriodicidadPago,
            tipoOrigen.EsExito ? tipoOrigen.Valor : TipoOrigenCredito.Nueva,
            fila.FinanciamientoId,
            fila.OrigenOperacion,
            fila.TipoOperacion,
            fila.CondicionMujerEmprendedora ?? "NA",
            fila.DestinoFinanciero,
            fila.ActividadDestino,
            fila.ParroquiaDestinoId,
            fila.CausalVinculacion,
            fila.ClaseGarantia ?? "GQ",
            fila.FechaConcesion,
            fila.FechaVencimiento,
            Tasa.DeMillonesimas(fila.TasaNominalAnualMillonesimas),
            Tasa.DeMillonesimas(fila.TasaEfectivaAnualMillonesimas),
            fila.FechaDesembolso,
            fila.TasaMaximaAplicadaMillonesimas is { } max ? Tasa.DeMillonesimas(max) : null,
            Dinero.DeCentavos(fila.InteresDevengadoCentavos),
            Dinero.DeCentavos(fila.InteresEnSuspensoCentavos),
            Dinero.DeCentavos(fila.SaldoCapitalCentavos),
            Dinero.DeCentavos(fila.CapitalVencidoCentavos),
            checked((int)fila.DiasMora),
            estadoCartera.EsExito ? estadoCartera.Valor : EstadoCarteraCredito.PorVencer,
            estado.EsExito ? estado.Valor : EstadoCredito.Concedido,
            titulo,
            cuotas,
            garantes);
    }

    private sealed class FilaCredito
    {
        public Guid CreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SolicitudId { get; init; }
        public Guid SocioId { get; init; }
        public Guid ProductoId { get; init; }
        public long MontoCentavos { get; init; }
        public long NumeroCuotas { get; init; }
        public string PeriodicidadPago { get; init; } = string.Empty;
        public string TipoOrigen { get; init; } = string.Empty;
        public Guid? FinanciamientoId { get; init; }
        public string OrigenOperacion { get; init; } = string.Empty;
        public string TipoOperacion { get; init; } = string.Empty;
        public string? CondicionMujerEmprendedora { get; init; }
        public string DestinoFinanciero { get; init; } = string.Empty;
        public string ActividadDestino { get; init; } = string.Empty;
        public string ParroquiaDestinoId { get; init; } = string.Empty;
        public string? CausalVinculacion { get; init; }
        public string? ClaseGarantia { get; init; }
        public DateOnly FechaConcesion { get; init; }
        public DateOnly FechaVencimiento { get; init; }
        public long TasaNominalAnualMillonesimas { get; init; }
        public long TasaEfectivaAnualMillonesimas { get; init; }
        public DateOnly? FechaDesembolso { get; init; }
        public long? TasaMaximaAplicadaMillonesimas { get; init; }
        public long InteresDevengadoCentavos { get; init; }
        public long InteresEnSuspensoCentavos { get; init; }
        public long SaldoCapitalCentavos { get; init; }
        public long CapitalVencidoCentavos { get; init; }
        public long DiasMora { get; init; }
        public string EstadoCartera { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaCuota
    {
        public Guid CuotaId { get; init; }
        public Guid CreditoId { get; init; }
        public long Numero { get; init; }
        public DateOnly Vencimiento { get; init; }
        public long CapitalCentavos { get; init; }
        public long InteresCentavos { get; init; }
        public long CapitalPagadoCentavos { get; init; }
        public long InteresPagadoCentavos { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaTitulo
    {
        public Guid TituloId { get; init; }
        public Guid CreditoId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string Numero { get; init; } = string.Empty;
        public DateOnly FechaSuscripcion { get; init; }
        public string Custodio { get; init; } = string.Empty;
        public Guid? ArchivoId { get; init; }
        public DateOnly? FechaDevolucion { get; init; }
    }

    private sealed class FilaGarante
    {
        public Guid GaranteId { get; init; }
        public Guid CreditoId { get; init; }
        public Guid SocioGaranteId { get; init; }
        public long PctBloqueoMillonesimas { get; init; }
    }
}
