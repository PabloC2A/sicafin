using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper para emisiones RESU y constancias NO RESU en
/// <c>rep_reporte_emitido</c> y <c>rep_reporte_emitido_linea</c> (<c>CU-D11.4</c>, <c>SCRUM-79</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ReporteResuRepositorio : IReporteResuRepositorio
{
    private const string SqlObtenerPeriodoContable = """
        SELECT p.periodo_contable_id AS PeriodoContableId,
               e.anio AS Anio,
               p.mes AS Mes,
               p.estado AS Estado
        FROM con_periodo_contable p
        JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
        WHERE p.periodo_contable_id = @periodoContableId
        LIMIT 1;
        """;

    private const string SqlObtenerCatalogoResu = """
        SELECT
            (SELECT estructura_id FROM rep_estructura_reporte WHERE codigo = 'RESU' ORDER BY vigente_desde DESC LIMIT 1) AS EstructuraResuIdTexto,
            (SELECT obligacion_id FROM rep_obligacion_reporte WHERE codigo = 'RESU' LIMIT 1) AS ObligacionResuIdTexto,
            (SELECT obligacion_id FROM rep_obligacion_reporte WHERE codigo = 'NO_RESU' LIMIT 1) AS ObligacionNoResuIdTexto;
        """;

    private const string SqlListarOperacionesVentana = """
        SELECT t.transaccion_id AS TransaccionId,
               t.socio_id AS SocioId,
               t.fecha_contable AS FechaContable,
               t.valor AS ValorCentavos,
               tt.afecta_efectivo AS AfectaEfectivo
        FROM tes_transaccion t
        JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
        WHERE t.estado = 'V'
          AND t.reversa_de_id IS NULL
          AND t.socio_id IS NOT NULL
          AND t.fecha_contable > @fechaDesdeExclusiva
          AND t.fecha_contable <= @fechaCorte
        ORDER BY t.fecha_contable ASC, t.transaccion_id ASC;
        """;

    private const string SqlListarFeriadosVigentes = """
        SELECT fecha
        FROM reg_feriado
        WHERE fecha >= @desde
          AND fecha <= @hasta
          AND vigente_desde <= @hasta
          AND (vigente_hasta IS NULL OR vigente_hasta >= @desde);
        """;

    private const string SqlInsertarReporte = """
        INSERT INTO rep_reporte_emitido (
            reporte_emitido_id,
            clase,
            tipo,
            estructura_id,
            tipo_estado,
            obligacion_id,
            periodo_contable_id,
            fecha_corte,
            version,
            reemplaza_emision_id,
            generado,
            elaborado_por,
            registros,
            es_carga_inicial,
            archivo_id,
            firmado_contador,
            firmado_representante,
            sesion_id,
            estado,
            enviado,
            acuse_recibo,
            acuse_archivo_id
        ) VALUES (
            @reporteEmitidoId,
            'NORMATIVO',
            'ESTRUCTURA',
            @estructuraId,
            NULL,
            @obligacionId,
            @periodoContableId,
            @fechaCorte,
            @version,
            @reemplazaEmisionId,
            @generado,
            @elaboradoPor,
            @registros,
            0,
            NULL,
            NULL,
            NULL,
            NULL,
            'GENERADO',
            NULL,
            NULL,
            NULL
        );
        """;

    private const string SqlInsertarLineaOperacion = """
        INSERT INTO rep_reporte_emitido_linea (
            reporte_emitido_id,
            linea,
            tipo,
            cuenta_contable_id,
            indicador_id,
            regla_cuadre_id,
            transaccion_id,
            socio_id,
            valor,
            numerador,
            denominador,
            tasa,
            valor_contable,
            diferencia,
            umbral_aplicado,
            resultado
        ) VALUES (
            @reporteEmitidoId,
            @linea,
            'OPERACION',
            NULL,
            NULL,
            NULL,
            @transaccionId,
            @socioId,
            @valor,
            NULL,
            NULL,
            NULL,
            NULL,
            0,
            @umbralAplicado,
            NULL
        );
        """;

    private const string SqlActualizarEstadoValidado = """
        UPDATE rep_reporte_emitido
        SET estado = 'VALIDADO'
        WHERE reporte_emitido_id = @reporteEmitidoId;
        """;

    private const string SqlRegistrarEnvio = """
        UPDATE rep_reporte_emitido
        SET estado = 'ENVIADO',
            enviado = @enviado
        WHERE reporte_emitido_id = @reporteEmitidoId;
        """;

    private const string SqlRegistrarAcuse = """
        UPDATE rep_reporte_emitido
        SET estado = @estadoFinal,
            acuse_recibo = @acuseRecibo,
            acuse_archivo_id = @acuseArchivoId
        WHERE reporte_emitido_id = @reporteEmitidoId;
        """;

    private const string SqlSelectReporteBase = """
        SELECT r.reporte_emitido_id AS ReporteEmitidoId,
               r.estructura_id AS EstructuraId,
               r.obligacion_id AS ObligacionId,
               o.codigo AS CodigoObligacion,
               r.periodo_contable_id AS PeriodoContableId,
               r.fecha_corte AS FechaCorte,
               r.version AS Version,
               r.reemplaza_emision_id AS ReemplazaEmisionIdTexto,
               r.generado AS GeneradoTexto,
               r.elaborado_por AS ElaboradoPor,
               r.registros AS Registros,
               r.estado AS Estado,
               r.enviado AS EnviadoTexto,
               r.acuse_recibo AS AcuseRecibo,
               r.acuse_archivo_id AS AcuseArchivoIdTexto
        FROM rep_reporte_emitido r
        LEFT JOIN rep_obligacion_reporte o ON o.obligacion_id = r.obligacion_id
        """;

    private const string SqlObtenerPorId = SqlSelectReporteBase + "\n" + """
        WHERE r.reporte_emitido_id = @reporteEmitidoId
        LIMIT 1;
        """;

    private const string SqlObtenerVigentePorPeriodo = SqlSelectReporteBase + "\n" + """
        WHERE r.periodo_contable_id = @periodoContableId
          AND r.estructura_id = @estructuraResuId
          AND r.estado <> 'REEMPLAZADO'
        ORDER BY r.version DESC
        LIMIT 1;
        """;

    private const string SqlListar = SqlSelectReporteBase + "\n" + """
        WHERE r.estructura_id = @estructuraResuId
          AND (@estado IS NULL OR r.estado = @estado)
        ORDER BY r.fecha_corte DESC, r.version DESC, r.reporte_emitido_id DESC
        LIMIT @limite;
        """;

    private const string SqlListarLineas = """
        SELECT linea AS Linea,
               transaccion_id AS TransaccionId,
               socio_id AS SocioId,
               valor AS ValorCentavos,
               umbral_aplicado AS UmbralAplicadoCentavos
        FROM rep_reporte_emitido_linea
        WHERE reporte_emitido_id = @reporteEmitidoId
          AND tipo = 'OPERACION'
        ORDER BY linea ASC;
        """;

    public ReporteResuRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<PeriodoContableResuInfo?> ObtenerPeriodoContable(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaPeriodoContable>(
            tx,
            SqlObtenerPeriodoContable,
            new { periodoContableId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var fechaCorte = new DateOnly(fila.Anio, fila.Mes, DateTime.DaysInMonth(fila.Anio, fila.Mes));
        return new PeriodoContableResuInfo(
            fila.PeriodoContableId,
            fila.Anio,
            fila.Mes,
            fila.Estado,
            fechaCorte);
    }

    /// <inheritdoc />
    public async Task<CatalogoResuInfo?> ObtenerCatalogoResu(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCatalogoResu>(
            tx,
            SqlObtenerCatalogoResu,
            parametros: null,
            ct).ConfigureAwait(false);

        if (fila is null
            || string.IsNullOrWhiteSpace(fila.EstructuraResuIdTexto)
            || string.IsNullOrWhiteSpace(fila.ObligacionResuIdTexto)
            || string.IsNullOrWhiteSpace(fila.ObligacionNoResuIdTexto))
        {
            return null;
        }

        return new CatalogoResuInfo(
            Guid.ParseExact(fila.EstructuraResuIdTexto, "D"),
            Guid.ParseExact(fila.ObligacionResuIdTexto, "D"),
            Guid.ParseExact(fila.ObligacionNoResuIdTexto, "D"));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OperacionResuCandidata>> ListarOperacionesVentana(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaDesdeExclusiva,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaOperacionVentana>(
            tx,
            SqlListarOperacionesVentana,
            new { fechaDesdeExclusiva, fechaCorte },
            ct).ConfigureAwait(false);

        return filas.Select(static f => new OperacionResuCandidata(
            f.TransaccionId,
            f.SocioId,
            f.FechaContable,
            Dinero.DeCentavos(f.ValorCentavos),
            f.AfectaEfectivo != 0)).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fechas = await ConsultaSql.ConsultarEnTransaccion<DateOnly>(
            tx,
            SqlListarFeriadosVigentes,
            new { desde, hasta },
            ct).ConfigureAwait(false);

        return new HashSet<DateOnly>(fechas);
    }

    /// <inheritdoc />
    public async Task<ReporteResu?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaReporteEmitido>(
            tx,
            SqlObtenerPorId,
            new { reporteEmitidoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var lineas = await CargarLineas(tx, fila.ReporteEmitidoId, ct).ConfigureAwait(false);
        return Mapear(fila, lineas);
    }

    /// <inheritdoc />
    public async Task<ReporteResu?> ObtenerVigentePorPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        Guid estructuraResuId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaReporteEmitido>(
            tx,
            SqlObtenerVigentePorPeriodo,
            new { periodoContableId, estructuraResuId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var lineas = await CargarLineas(tx, fila.ReporteEmitidoId, ct).ConfigureAwait(false);
        return Mapear(fila, lineas);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReporteResu>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraResuId,
        string? estado = null,
        int limite = 200,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var limiteEfectivo = Math.Clamp(limite, 1, 500);
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaReporteEmitido>(
            tx,
            SqlListar,
            new { estructuraResuId, estado, limite = limiteEfectivo },
            ct).ConfigureAwait(false);

        return filas.Select(static f => Mapear(f, [])).ToArray();
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReporteResu reporte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(reporte);

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarReporte,
            new
            {
                reporteEmitidoId = reporte.ReporteEmitidoId,
                estructuraId = reporte.EstructuraId,
                obligacionId = reporte.ObligacionId,
                periodoContableId = reporte.PeriodoContableId,
                fechaCorte = reporte.FechaCorte,
                version = reporte.Version,
                reemplazaEmisionId = reporte.ReemplazaEmisionId?.ToString("D", CultureInfo.InvariantCulture),
                generado = FormatearUtc(reporte.GeneradoUtc),
                elaboradoPor = reporte.ElaboradoPor,
                registros = reporte.Registros,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var linea in reporte.Lineas)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarLineaOperacion,
                new
                {
                    reporteEmitidoId = reporte.ReporteEmitidoId,
                    linea = linea.Linea,
                    transaccionId = linea.TransaccionId,
                    socioId = linea.SocioId,
                    valor = linea.Valor.Centavos,
                    umbralAplicado = linea.UmbralAplicado.Centavos,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task ActualizarEstadoValidado(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarEstadoValidado,
            new { reporteEmitidoId },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> RegistrarEnvio(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        DateTimeOffset enviadoUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var filas = await tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlRegistrarEnvio,
            new
            {
                reporteEmitidoId,
                enviado = FormatearUtc(enviadoUtc),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas > 0;
    }

    /// <inheritdoc />
    public async Task<bool> RegistrarAcuse(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        string estadoFinal,
        string acuseRecibo,
        Guid? acuseArchivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var filas = await tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlRegistrarAcuse,
            new
            {
                reporteEmitidoId,
                estadoFinal,
                acuseRecibo,
                acuseArchivoId = acuseArchivoId?.ToString("D", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas > 0;
    }

    private static async Task<IReadOnlyList<LineaOperacionResu>> CargarLineas(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct)
    {
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaLineaOperacion>(
            tx,
            SqlListarLineas,
            new { reporteEmitidoId },
            ct).ConfigureAwait(false);

        return filas.Select(static l => new LineaOperacionResu(
            l.Linea,
            l.TransaccionId,
            l.SocioId,
            Dinero.DeCentavos(l.ValorCentavos),
            Dinero.DeCentavos(l.UmbralAplicadoCentavos))).ToArray();
    }

    private static ReporteResu Mapear(FilaReporteEmitido fila, IReadOnlyList<LineaOperacionResu> lineas)
    {
        Guid? reemplazaId = string.IsNullOrWhiteSpace(fila.ReemplazaEmisionIdTexto)
            ? null
            : Guid.ParseExact(fila.ReemplazaEmisionIdTexto, "D");
        DateTimeOffset? enviadoUtc = string.IsNullOrWhiteSpace(fila.EnviadoTexto)
            ? null
            : DateTimeOffset.Parse(fila.EnviadoTexto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        Guid? acuseArchivoId = string.IsNullOrWhiteSpace(fila.AcuseArchivoIdTexto)
            ? null
            : Guid.ParseExact(fila.AcuseArchivoIdTexto, "D");
        var esNoResu = string.Equals(fila.CodigoObligacion, ReporteResu.CodigoObligacionNoResu, StringComparison.Ordinal)
            || fila.Registros == 0;

        return ReporteResu.Reconstituir(
            fila.ReporteEmitidoId,
            fila.EstructuraId,
            fila.ObligacionId,
            esNoResu,
            fila.PeriodoContableId,
            fila.FechaCorte,
            fila.Version,
            reemplazaId,
            DateTimeOffset.Parse(fila.GeneradoTexto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            fila.ElaboradoPor,
            fila.Registros,
            fila.Estado,
            enviadoUtc,
            fila.AcuseRecibo,
            acuseArchivoId,
            lineas);
    }

    private static string FormatearUtc(DateTimeOffset utc) =>
        utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private sealed class FilaPeriodoContable
    {
        public Guid PeriodoContableId { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaCatalogoResu
    {
        public string? EstructuraResuIdTexto { get; init; }
        public string? ObligacionResuIdTexto { get; init; }
        public string? ObligacionNoResuIdTexto { get; init; }
    }

    private sealed class FilaOperacionVentana
    {
        public Guid TransaccionId { get; init; }
        public Guid SocioId { get; init; }
        public DateOnly FechaContable { get; init; }
        public long ValorCentavos { get; init; }
        public long AfectaEfectivo { get; init; }
    }

    private sealed class FilaReporteEmitido
    {
        public Guid ReporteEmitidoId { get; init; }
        public Guid EstructuraId { get; init; }
        public Guid ObligacionId { get; init; }
        public string? CodigoObligacion { get; init; }
        public Guid PeriodoContableId { get; init; }
        public DateOnly FechaCorte { get; init; }
        public int Version { get; init; }
        public string? ReemplazaEmisionIdTexto { get; init; }
        public string GeneradoTexto { get; init; } = string.Empty;
        public Guid ElaboradoPor { get; init; }
        public int Registros { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? EnviadoTexto { get; init; }
        public string? AcuseRecibo { get; init; }
        public string? AcuseArchivoIdTexto { get; init; }
    }

    private sealed class FilaLineaOperacion
    {
        public int Linea { get; init; }
        public Guid TransaccionId { get; init; }
        public Guid SocioId { get; init; }
        public long ValorCentavos { get; init; }
        public long UmbralAplicadoCentavos { get; init; }
    }
}
