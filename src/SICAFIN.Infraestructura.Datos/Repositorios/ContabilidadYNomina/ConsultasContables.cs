using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>
/// Implementación Dapper de <see cref="IConsultasContables"/> sobre las vistas <c>v_con_*</c> y las
/// consultas normadas en <c>database/sqlite/06_consultas_reportes_basicos.sql</c> (<c>U-01 CA-3</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ConsultasContables : IConsultasContables
{
    private const string NombreArchivoSql = "06_consultas_reportes_basicos.sql";

    private const string ClaveBalanceGeneral = "BALANCE_GENERAL";
    private const string ClaveResultadoBalance = "BALANCE_GENERAL · resultado";
    private const string ClaveEstadoResultados = "ESTADO_RESULTADOS";
    private const string ClaveResultadoEjercicio = "ESTADO_RESULTADOS · resultado";
    private const string ClaveBalanceComprobacion = "BALANCE_COMPROBACION";
    private const string ClaveSaldoInicialMayor = "MAYOR_GENERAL · saldo inicial";
    private const string ClaveMovimientosMayor = "MAYOR_GENERAL · movimientos";
    private const string ClaveFlujoEfectivo = "FLUJO_EFECTIVO";
    private const string ClavePreliminar = "PRELIMINAR";

    private static readonly string[] ClavesRequeridas =
    [
        ClaveBalanceGeneral, ClaveResultadoBalance, ClaveEstadoResultados, ClaveResultadoEjercicio,
        ClaveBalanceComprobacion, ClaveSaldoInicialMayor, ClaveMovimientosMayor, ClaveFlujoEfectivo, ClavePreliminar,
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasCuentasSaldo =
    [
        new("codigo", "Código"),
        new("nombre", "Cuenta"),
        new("nivel", "Nivel"),
        new("naturaleza", "Naturaleza"),
        new("saldo", "Saldo ($)"),
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasBalanceComprobacion =
    [
        new("codigo", "Código"),
        new("nombre", "Cuenta"),
        new("nivel", "Nivel"),
        new("suma_debe", "Suma debe ($)"),
        new("suma_haber", "Suma haber ($)"),
        new("saldo_deudor", "Saldo deudor ($)"),
        new("saldo_acreedor", "Saldo acreedor ($)"),
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasMayorGeneral =
    [
        new("codigo", "Código"),
        new("nombre", "Cuenta"),
        new("fecha", "Fecha"),
        new("numero", "Asiento"),
        new("glosa", "Glosa"),
        new("debe", "Debe ($)"),
        new("haber", "Haber ($)"),
        new("saldo", "Saldo ($)"),
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasDiarioGeneral =
    [
        new("fecha", "Fecha"),
        new("numero", "Asiento"),
        new("tipo", "Tipo"),
        new("cuenta", "Código"),
        new("nombre_cuenta", "Cuenta"),
        new("glosa", "Glosa"),
        new("debe", "Debe ($)"),
        new("haber", "Haber ($)"),
        new("referencia", "Referencia"),
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasFlujoEfectivo =
    [
        new("actividad", "Actividad"),
        new("cuenta", "Código"),
        new("nombre_cuenta", "Cuenta"),
        new("saldo_inicial", "Saldo inicial ($)"),
        new("saldo_final", "Saldo final ($)"),
        new("variacion", "Variación ($)"),
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasPresupuestoContraReal =
    [
        new("anio", "Año"),
        new("mes", "Mes"),
        new("cuenta", "Código"),
        new("nombre_cuenta", "Cuenta"),
        new("presupuestado", "Presupuestado ($)"),
        new("ejecutado", "Ejecutado ($)"),
        new("diferencia", "Variación ($)"),
    ];

    private static readonly IReadOnlyList<ColumnaReporte> ColumnasPlanDeCuentas =
    [
        new("codigo", "Código"),
        new("nombre", "Cuenta"),
        new("nivel", "Nivel"),
        new("naturaleza", "Naturaleza"),
        new("movimiento", "Movimiento"),
        new("codigo_padre", "Cuenta padre"),
        new("vigente_desde", "Vigente desde"),
        new("vigente_hasta", "Vigente hasta"),
    ];

    private readonly ConsultaSql _consultas;
    private static readonly Lazy<IReadOnlyDictionary<string, string>> ConsultasPublicadas =
        new(() => CargarConsultas(Path.Combine(AppContext.BaseDirectory, NombreArchivoSql)));
    private readonly TimeProvider _reloj;
    private readonly Lazy<IReadOnlyDictionary<string, string>> _consultasBasicas;

    /// <summary>Inicializa el repositorio de consultas contables.</summary>
    /// <param name="consultas">Ejecutor Dapper sobre conexiones de solo lectura.</param>
    /// <param name="rutaArchivoSql">Ruta opcional a <c>06_consultas_reportes_basicos.sql</c>.</param>
    /// <param name="reloj">Proveedor de reloj determinista (<c>ADR-036</c>).</param>
    public ConsultasContables(ConsultaSql consultas, string? rutaArchivoSql = null, TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        _consultas = consultas;
        _reloj = reloj ?? TimeProvider.System;
        _consultasBasicas = rutaArchivoSql is null
            ? ConsultasPublicadas
            : new(() => CargarConsultas(rutaArchivoSql));
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> BalanceGeneral(
        DateOnly corte,
        int? nivel = null,
        CancellationToken ct = default)
    {
        if (ValidarNivel(nivel) is { } errorNivel)
        {
            return errorNivel;
        }

        if (!TryObtenerSql(ClaveBalanceGeneral, out var sqlBalance, out var errorSql)
            || !TryObtenerSql(ClaveResultadoBalance, out var sqlResultado, out errorSql))
        {
            return errorSql!;
        }

        var filasCrudas = await _consultas.Consultar<dynamic>(sqlBalance, new { corte, nivel }, ct).ConfigureAwait(false);
        var resultadoEjercicio = await _consultas.ConsultarEscalar<long>(sqlResultado, new { corte }, ct).ConfigureAwait(false);
        var esPreliminar = await ConsultarEsPreliminar(corte, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count + 1);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = LeerTexto(dict, "codigo"),
                ["nombre"] = LeerTexto(dict, "nombre"),
                ["nivel"] = LeerEntero(dict, "nivel"),
                ["naturaleza"] = LeerTexto(dict, "naturaleza"),
                ["saldo"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo")),
            });
        }

        if (resultadoEjercicio != 0L)
        {
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = "RESULTADO",
                ["nombre"] = "Resultado del ejercicio (pendiente de cierre)",
                ["nivel"] = 1,
                ["naturaleza"] = "A",
                ["saldo"] = Dinero.DeCentavos(resultadoEjercicio),
            });
        }

        return new TablaReporte("Balance General", corte, esPreliminar, ColumnasCuentasSaldo, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> EstadoResultados(
        DateOnly corte,
        int? nivel = null,
        CancellationToken ct = default)
    {
        if (ValidarNivel(nivel) is { } errorNivel)
        {
            return errorNivel;
        }

        if (!TryObtenerSql(ClaveEstadoResultados, out var sqlEstado, out var errorSql)
            || !TryObtenerSql(ClaveResultadoEjercicio, out var sqlResultado, out errorSql))
        {
            return errorSql!;
        }

        var filasCrudas = await _consultas.Consultar<dynamic>(sqlEstado, new { corte, nivel }, ct).ConfigureAwait(false);
        var resultado = await _consultas.ConsultarEscalar<long>(sqlResultado, new { corte }, ct).ConfigureAwait(false);
        var esPreliminar = await ConsultarEsPreliminar(corte, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count + 1);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = LeerTexto(dict, "codigo"),
                ["nombre"] = LeerTexto(dict, "nombre"),
                ["nivel"] = LeerEntero(dict, "nivel"),
                ["naturaleza"] = LeerTexto(dict, "naturaleza"),
                ["saldo"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo")),
            });
        }

        if (resultado != 0L)
        {
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = "RESULTADO",
                ["nombre"] = "Excedente o pérdida del ejercicio",
                ["nivel"] = 1,
                ["naturaleza"] = "A",
                ["saldo"] = Dinero.DeCentavos(resultado),
            });
        }

        return new TablaReporte("Estado de Resultados", corte, esPreliminar, ColumnasCuentasSaldo, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> BalanceComprobacion(
        DateOnly corte,
        int? nivel = null,
        CancellationToken ct = default)
    {
        if (ValidarNivel(nivel) is { } errorNivel)
        {
            return errorNivel;
        }

        if (!TryObtenerSql(ClaveBalanceComprobacion, out var sql, out var errorSql))
        {
            return errorSql!;
        }

        var filasCrudas = await _consultas.Consultar<dynamic>(sql, new { corte, nivel }, ct).ConfigureAwait(false);
        var esPreliminar = await ConsultarEsPreliminar(corte, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = LeerTexto(dict, "codigo"),
                ["nombre"] = LeerTexto(dict, "nombre"),
                ["nivel"] = LeerEntero(dict, "nivel"),
                ["suma_debe"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "suma_debe")),
                ["suma_haber"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "suma_haber")),
                ["saldo_deudor"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo_deudor")),
                ["saldo_acreedor"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo_acreedor")),
            });
        }

        return new TablaReporte("Balance de Comprobación", corte, esPreliminar, ColumnasBalanceComprobacion, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> MayorGeneral(
        Guid? cuentaContableId,
        DateOnly desde,
        DateOnly corte,
        CancellationToken ct = default)
    {
        if (desde > corte)
        {
            return Error.Funcional("E-REP-RANGO-FECHAS", "La fecha inicial no puede ser posterior a la fecha de corte.");
        }

        if (cuentaContableId == Guid.Empty)
        {
            return Error.Funcional("E-REP-CUENTA", "El identificador de la cuenta contable no es válido.");
        }

        if (!TryObtenerSql(ClaveSaldoInicialMayor, out var sqlInicial, out var errorSql)
            || !TryObtenerSql(ClaveMovimientosMayor, out var sqlMovimientos, out errorSql))
        {
            return errorSql!;
        }

        var saldosIniciales = await _consultas.Consultar<dynamic>(
            sqlInicial,
            new { desde, cuenta = cuentaContableId },
            ct).ConfigureAwait(false);

        var movimientos = await _consultas.Consultar<dynamic>(
            sqlMovimientos,
            new { desde, corte, cuenta = cuentaContableId },
            ct).ConfigureAwait(false);

        var esPreliminar = await ConsultarEsPreliminar(corte, ct).ConfigureAwait(false);

        var movimientosPorCodigo = new Dictionary<string, List<IReadOnlyDictionary<string, object?>>>(StringComparer.Ordinal);
        foreach (var cruda in movimientos)
        {
            var dict = (IDictionary<string, object>)cruda;
            var codigo = LeerTexto(dict, "codigo");
            if (!movimientosPorCodigo.TryGetValue(codigo, out var lista))
            {
                lista = [];
                movimientosPorCodigo[codigo] = lista;
            }

            lista.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = codigo,
                ["nombre"] = LeerTexto(dict, "nombre"),
                ["fecha"] = LeerTexto(dict, "fecha"),
                ["numero"] = LeerTexto(dict, "numero"),
                ["glosa"] = LeerTexto(dict, "glosa"),
                ["debe"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "debe")),
                ["haber"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "haber")),
                ["saldo"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo")),
            });
        }

        var inicialesPorCodigo = new Dictionary<string, (string Nombre, long SaldoInicial)>(StringComparer.Ordinal);
        foreach (var cruda in saldosIniciales)
        {
            var dict = (IDictionary<string, object>)cruda;
            var codigo = LeerTexto(dict, "codigo");
            inicialesPorCodigo[codigo] = (LeerTexto(dict, "nombre"), LeerEnteroLargo(dict, "saldo_inicial"));
        }

        var codigosOrdenados = movimientosPorCodigo.Keys
            .Union(inicialesPorCodigo.Keys, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        var filas = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var codigo in codigosOrdenados)
        {
            if (inicialesPorCodigo.TryGetValue(codigo, out var inicial) && inicial.SaldoInicial != 0L)
            {
                filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = codigo,
                    ["nombre"] = inicial.Nombre,
                    ["fecha"] = desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["numero"] = "SALDO_INICIAL",
                    ["glosa"] = "Saldo inicial anterior al rango",
                    ["debe"] = Dinero.Cero,
                    ["haber"] = Dinero.Cero,
                    ["saldo"] = Dinero.DeCentavos(inicial.SaldoInicial),
                });
            }

            if (movimientosPorCodigo.TryGetValue(codigo, out var movs))
            {
                filas.AddRange(movs);
            }
        }

        return new TablaReporte("Mayor General", corte, esPreliminar, ColumnasMayorGeneral, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> DiarioGeneral(
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        if (desde > hasta)
        {
            return Error.Funcional("E-REP-RANGO-FECHAS", "La fecha inicial no puede ser posterior a la fecha final.");
        }

        const string sql = """
            SELECT fecha,
                   numero,
                   tipo,
                   glosa,
                   cuenta,
                   nombre_cuenta,
                   debe,
                   haber,
                   COALESCE(referencia, '') AS referencia
            FROM v_con_diario_general
            WHERE fecha BETWEEN @desde AND @hasta
            ORDER BY fecha ASC, numero ASC, cuenta ASC;
            """;

        var filasCrudas = await _consultas.Consultar<dynamic>(sql, new { desde, hasta }, ct).ConfigureAwait(false);
        var esPreliminar = await ConsultarEsPreliminar(hasta, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["fecha"] = LeerTexto(dict, "fecha"),
                ["numero"] = LeerTexto(dict, "numero"),
                ["tipo"] = LeerTexto(dict, "tipo"),
                ["cuenta"] = LeerTexto(dict, "cuenta"),
                ["nombre_cuenta"] = LeerTexto(dict, "nombre_cuenta"),
                ["glosa"] = LeerTexto(dict, "glosa"),
                ["debe"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "debe")),
                ["haber"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "haber")),
                ["referencia"] = LeerTexto(dict, "referencia"),
            });
        }

        return new TablaReporte("Diario General", hasta, esPreliminar, ColumnasDiarioGeneral, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> SaldosAlCorte(
        DateOnly corte,
        IReadOnlyList<string> grupos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(grupos);

        var gruposValidos = grupos
            .Where(static g => !string.IsNullOrWhiteSpace(g))
            .Select(static g => g.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (gruposValidos.Length == 0 || gruposValidos.Any(static g => g.Length != 1 || g[0] < '1' || g[0] > '9'))
        {
            return Error.Funcional("E-REP-GRUPOS", "Indique al menos un grupo contable válido entre 1 y 9.");
        }

        const string sql = """
            SELECT pc.codigo,
                   pc.nombre,
                   pc.nivel,
                   pc.naturaleza,
                   COALESCE(sum(CASE WHEN pc.naturaleza = 'D' THEN m.debe - m.haber ELSE m.haber - m.debe END), 0) AS saldo
            FROM con_plan_cuenta pc
            LEFT JOIN v_con_cuenta_ancestro h ON h.ancestro_id = pc.cuenta_contable_id
            LEFT JOIN v_con_movimiento_cuenta m ON m.cuenta_contable_id = h.cuenta_contable_id AND m.fecha <= @corte
            WHERE substr(pc.codigo, 1, 1) IN @grupos
            GROUP BY pc.cuenta_contable_id
            ORDER BY pc.codigo;
            """;

        var filasCrudas = await _consultas.Consultar<dynamic>(sql, new { corte, grupos = gruposValidos }, ct).ConfigureAwait(false);
        var esPreliminar = await ConsultarEsPreliminar(corte, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = LeerTexto(dict, "codigo"),
                ["nombre"] = LeerTexto(dict, "nombre"),
                ["nivel"] = LeerEntero(dict, "nivel"),
                ["naturaleza"] = LeerTexto(dict, "naturaleza"),
                ["saldo"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo")),
            });
        }

        return new TablaReporte("Saldos al Corte", corte, esPreliminar, ColumnasCuentasSaldo, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> FlujoEfectivo(DateOnly corte, CancellationToken ct = default)
    {
        if (!TryObtenerSql(ClaveFlujoEfectivo, out var sql, out var errorSql))
        {
            return errorSql!;
        }

        var filasCrudas = await _consultas.Consultar<dynamic>(sql, new { corte }, ct).ConfigureAwait(false);
        var esPreliminar = await ConsultarEsPreliminar(corte, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["actividad"] = LeerTexto(dict, "actividad"),
                ["cuenta"] = LeerTexto(dict, "cuenta"),
                ["nombre_cuenta"] = LeerTexto(dict, "nombre_cuenta"),
                ["saldo_inicial"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo_inicial")),
                ["saldo_final"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "saldo_final")),
                ["variacion"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "variacion")),
            });
        }

        return new TablaReporte("Flujo de Efectivo", corte, esPreliminar, ColumnasFlujoEfectivo, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> PresupuestoContraReal(Guid ejercicioId, CancellationToken ct = default)
    {
        if (ejercicioId == Guid.Empty)
        {
            return Error.Funcional("E-REP-EJERCICIO", "El identificador del ejercicio contable no es válido.");
        }

        const string sqlEjercicio = """
            SELECT anio AS Anio, estado AS Estado
            FROM con_ejercicio
            WHERE ejercicio_id = @ejercicioId
            LIMIT 1;
            """;

        var ejercicio = await _consultas.ConsultarUno<FilaEjercicio>(sqlEjercicio, new { ejercicioId }, ct).ConfigureAwait(false);
        if (ejercicio is null)
        {
            return Error.Funcional("E-REP-EJERCICIO-NO-EXISTE", "El ejercicio contable solicitado no existe.");
        }

        const string sql = """
            SELECT anio,
                   mes,
                   cuenta,
                   nombre_cuenta,
                   presupuestado,
                   ejecutado,
                   (presupuestado - ejecutado) AS diferencia
            FROM v_con_presupuesto_real
            WHERE ejercicio_id = @ejercicioId
            ORDER BY mes ASC, cuenta ASC;
            """;

        var filasCrudas = await _consultas.Consultar<dynamic>(sql, new { ejercicioId }, ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["anio"] = LeerEntero(dict, "anio"),
                ["mes"] = LeerEntero(dict, "mes"),
                ["cuenta"] = LeerTexto(dict, "cuenta"),
                ["nombre_cuenta"] = LeerTexto(dict, "nombre_cuenta"),
                ["presupuestado"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "presupuestado")),
                ["ejecutado"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "ejecutado")),
                ["diferencia"] = Dinero.DeCentavos(LeerEnteroLargo(dict, "diferencia")),
            });
        }

        var corte = new DateOnly(ejercicio.Anio, 12, 31);
        var esPreliminar = !string.Equals(ejercicio.Estado, "CERRADO", StringComparison.Ordinal);

        return new TablaReporte("Presupuesto contra Real", corte, esPreliminar, ColumnasPresupuestoContraReal, filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<TablaReporte>> PlanDeCuentas(CancellationToken ct = default)
    {
        const string sqlFecha = """
            SELECT fecha_negocio
            FROM reg_fecha_operativa
            WHERE estado IN ('ABIERTA', 'EN_CIERRE')
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fechaOperativa = await _consultas.ConsultarEscalar<string>(sqlFecha, ct: ct).ConfigureAwait(false);
        var corte = DateOnly.TryParseExact(fechaOperativa, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : RelojNegocio.FechaActual(_reloj);

        const string sql = """
            SELECT codigo,
                   nombre,
                   nivel,
                   naturaleza,
                   movimiento,
                   COALESCE(codigo_padre, '') AS codigo_padre,
                   vigente_desde,
                   COALESCE(vigente_hasta, '') AS vigente_hasta
            FROM v_con_plan_cuentas
            ORDER BY codigo ASC;
            """;

        var filasCrudas = await _consultas.Consultar<dynamic>(sql, ct: ct).ConfigureAwait(false);

        var filas = new List<IReadOnlyDictionary<string, object?>>(filasCrudas.Count);
        foreach (var cruda in filasCrudas)
        {
            var dict = (IDictionary<string, object>)cruda;
            filas.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["codigo"] = LeerTexto(dict, "codigo"),
                ["nombre"] = LeerTexto(dict, "nombre"),
                ["nivel"] = LeerEntero(dict, "nivel"),
                ["naturaleza"] = LeerTexto(dict, "naturaleza"),
                ["movimiento"] = LeerEnteroLargo(dict, "movimiento") == 1L,
                ["codigo_padre"] = LeerTexto(dict, "codigo_padre"),
                ["vigente_desde"] = LeerTexto(dict, "vigente_desde"),
                ["vigente_hasta"] = LeerTexto(dict, "vigente_hasta"),
            });
        }

        return new TablaReporte("Plan de Cuentas", corte, EsPreliminar: false, ColumnasPlanDeCuentas, filas);
    }

    private async Task<bool> ConsultarEsPreliminar(DateOnly corte, CancellationToken ct)
    {
        if (!TryObtenerSql(ClavePreliminar, out var sql, out _))
        {
            return true;
        }

        var preliminar = await _consultas.ConsultarEscalar<long>(sql, new { corte }, ct).ConfigureAwait(false);
        return preliminar != 0L;
    }

    private bool TryObtenerSql(string clave, out string sql, out Error? error)
    {
        try
        {
            if (_consultasBasicas.Value.TryGetValue(clave, out var encontrado))
            {
                sql = encontrado;
                error = null;
                return true;
            }

            sql = string.Empty;
            error = Error.Tecnico(
                "E-REP-SQL-CLAVE",
                $"No se encontró la consulta '{clave}' en {NombreArchivoSql}.");
            return false;
        }
        catch (FileNotFoundException)
        {
            sql = string.Empty;
            error = Error.Tecnico(
                "E-REP-SQL-NO-ENCONTRADO",
                $"No se encontró el archivo de consultas contables {NombreArchivoSql}.");
            return false;
        }
    }

    /// <summary>Comprueba las consultas del paquete antes de aceptar solicitudes.</summary>
    public static void ValidarConsultasPublicadas() => _ = ConsultasPublicadas.Value;

    private static IReadOnlyDictionary<string, string> CargarConsultas(string ruta)
    {
        var consultas = ConsultaSql.CargarConsultasReportesBasicos(ruta);
        foreach (var clave in ClavesRequeridas)
        {
            if (!consultas.ContainsKey(clave))
            {
                throw new InvalidDataException($"Falta la consulta contable '{clave}' en {NombreArchivoSql}.");
            }
        }

        return consultas;
    }

    private static Error? ValidarNivel(int? nivel) =>
        nivel is < 1 or > 9
            ? Error.Funcional("E-REP-NIVEL", "El nivel de detalle contable debe estar entre 1 y 9.")
            : null;

    private static string LeerTexto(IDictionary<string, object> fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is not null && valor is not DBNull
            ? Convert.ToString(valor, CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;

    private static int LeerEntero(IDictionary<string, object> fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is not null && valor is not DBNull
            ? Convert.ToInt32(valor, CultureInfo.InvariantCulture)
            : 0;

    private static long LeerEnteroLargo(IDictionary<string, object> fila, string clave) =>
        fila.TryGetValue(clave, out var valor) && valor is not null && valor is not DBNull
            ? Convert.ToInt64(valor, CultureInfo.InvariantCulture)
            : 0L;

    private sealed class FilaEjercicio
    {
        public int Anio { get; init; }
        public string Estado { get; init; } = string.Empty;
    }
}
