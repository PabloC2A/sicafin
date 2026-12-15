using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Reportes;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Reportes;

/// <summary>
/// Repositorio SQL directo con Dapper para el módulo Reportes e indicadores
/// (<c>rep_estructura_reporte</c>, <c>rep_campo_estructura</c>, <c>rep_regla_cuadre</c>,
/// <c>rep_reporte_emitido</c>, <c>rep_reporte_emitido_linea</c>).
/// </summary>
public sealed class ReportesEIndicadoresRepositorio : IReportesEIndicadoresRepositorio
{
    private readonly TimeProvider _reloj;

    public ReportesEIndicadoresRepositorio(TimeProvider? reloj = null)
    {
        _reloj = reloj ?? TimeProvider.System;
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<PeriodoContableInfo?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   p.ejercicio_id AS EjercicioId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '-1 day') AS FechaCorte,
                   p.estado AS Estado,
                   p.fecha_validacion_b11 AS FechaValidacionB11
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.periodo_contable_id = @periodoContableId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(new CommandDefinition(
            sql,
            new { periodoContableId = periodoContableId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MapearPeriodo(fila);
    }

    /// <inheritdoc />
    public async Task<PeriodoContableInfo?> ObtenerPeriodoPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   p.ejercicio_id AS EjercicioId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '-1 day') AS FechaCorte,
                   p.estado AS Estado,
                   p.fecha_validacion_b11 AS FechaValidacionB11
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE e.anio = @anio AND p.mes = @mes;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(new CommandDefinition(
            sql,
            new { anio = fechaCorte.Year, mes = fechaCorte.Month },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MapearPeriodo(fila);
    }

    /// <inheritdoc />
    public async Task ActualizarEstadoPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        string nuevoEstado,
        DateTimeOffset? fechaValidacionB11Utc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(nuevoEstado);

        const string sql = """
            UPDATE con_periodo_contable
            SET estado = @nuevoEstado,
                fecha_validacion_b11 = COALESCE(@fechaValidacionB11, fecha_validacion_b11)
            WHERE periodo_contable_id = @periodoContableId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                periodoContableId = periodoContableId.ToString("D"),
                nuevoEstado,
                fechaValidacionB11 = fechaValidacionB11Utc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SaldoCuentaCierreInfo>> ObtenerSaldosCierrePeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        // Prioriza v_con_saldo_cuenta_corte (excluye asientos CIERRE en grupos 4 y 5),
        // complementado con con_saldo_contable congelado si no existen movimientos en el período.
        const string sql = """
            SELECT pc.cuenta_contable_id AS CuentaContableId,
                   pc.codigo AS Codigo,
                   pc.nombre AS Nombre,
                   substr(pc.codigo, 1, 1) AS Grupo,
                   pc.naturaleza AS Naturaleza,
                   pc.movimiento AS Movimiento,
                   CASE
                     WHEN v.saldo <> 0 THEN v.saldo
                     ELSE COALESCE(sc.saldo_final, 0)
                   END AS SaldoCentavos
            FROM v_con_saldo_cuenta_corte v
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = v.cuenta_contable_id
            LEFT JOIN con_saldo_contable sc
                   ON sc.cuenta_contable_id = v.cuenta_contable_id
                  AND sc.periodo_contable_id = v.periodo_contable_id
            WHERE v.periodo_contable_id = @periodoContableId
              AND pc.movimiento = 1
              AND (v.saldo <> 0 OR COALESCE(sc.saldo_final, 0) <> 0)
            ORDER BY pc.codigo ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaSaldoCuenta>(new CommandDefinition(
            sql,
            new { periodoContableId = periodoContableId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return
        [
            .. filas.Select(static f => new SaldoCuentaCierreInfo(
                Guid.Parse(f.CuentaContableId),
                f.Codigo,
                f.Nombre,
                f.Grupo,
                f.Naturaleza,
                f.Movimiento != 0,
                f.SaldoCentavos)),
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FlujoEfectivoCuentaInfo>> ObtenerFlujoEfectivoPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT f.cuenta_contable_id AS CuentaContableId,
                   f.cuenta AS Codigo,
                   f.nombre_cuenta AS Nombre,
                   f.actividad AS Actividad,
                   f.saldo_inicial AS SaldoInicialCentavos,
                   f.saldo_final AS SaldoFinalCentavos,
                   f.variacion AS VariacionCentavos
            FROM v_con_flujo_efectivo f
            WHERE f.periodo_contable_id = @periodoContableId
              AND (f.saldo_inicial <> 0 OR f.saldo_final <> 0 OR f.variacion <> 0)
            ORDER BY f.actividad ASC, f.cuenta ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaFlujoEfectivo>(new CommandDefinition(
            sql,
            new { periodoContableId = periodoContableId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return
        [
            .. filas.Select(static f => new FlujoEfectivoCuentaInfo(
                Guid.Parse(f.CuentaContableId),
                f.Codigo,
                f.Nombre,
                f.Actividad,
                f.SaldoInicialCentavos,
                f.SaldoFinalCentavos,
                f.VariacionCentavos)),
        ];
    }

    /// <inheritdoc />
    public async Task<TotalesEcuacionBalanceInfo> ObtenerTotalesBalancePeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            WITH saldos AS (
              SELECT pc.cuenta_contable_id,
                     substr(pc.codigo, 1, 1) AS grupo,
                     pc.naturaleza,
                     CASE
                       WHEN v.saldo <> 0 THEN v.saldo
                       ELSE COALESCE(sc.saldo_final, 0)
                     END AS saldo
              FROM v_con_saldo_cuenta_corte v
              JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = v.cuenta_contable_id
              LEFT JOIN con_saldo_contable sc
                     ON sc.cuenta_contable_id = v.cuenta_contable_id
                    AND sc.periodo_contable_id = v.periodo_contable_id
              WHERE v.periodo_contable_id = @periodoContableId
                AND pc.movimiento = 1
            )
            SELECT COALESCE(SUM(CASE WHEN grupo = '1' THEN CASE WHEN naturaleza = 'D' THEN saldo ELSE -saldo END ELSE 0 END), 0) AS ActivoCentavos,
                   COALESCE(SUM(CASE WHEN grupo = '2' THEN CASE WHEN naturaleza = 'A' THEN saldo ELSE -saldo END ELSE 0 END), 0) AS PasivoCentavos,
                   COALESCE(SUM(CASE WHEN grupo = '3' THEN CASE WHEN naturaleza = 'A' THEN saldo ELSE -saldo END ELSE 0 END), 0) AS PatrimonioCentavos,
                   COALESCE((
                     SELECT SUM(m.haber - m.debe)
                     FROM v_con_movimiento_cuenta m
                     JOIN con_periodo_contable p2 ON p2.periodo_contable_id = m.periodo_contable_id
                     JOIN con_ejercicio e2 ON e2.ejercicio_id = p2.ejercicio_id
                     JOIN con_periodo_contable p ON p.periodo_contable_id = @periodoContableId
                     JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
                     WHERE m.grupo IN ('4', '5')
                       AND (e2.anio * 100 + p2.mes) <= (e.anio * 100 + p.mes)
                   ), 0) AS ResultadoEjercicioCentavos
            FROM saldos;
            """;

        var fila = await tx.Conexion.QuerySingleAsync<FilaTotalesBalance>(new CommandDefinition(
            sql,
            new { periodoContableId = periodoContableId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return new TotalesEcuacionBalanceInfo(
            fila.ActivoCentavos,
            fila.PasivoCentavos,
            fila.PatrimonioCentavos,
            fila.ResultadoEjercicioCentavos);
    }

    /// <inheritdoc />
    public async Task<long> ObtenerSaldoContableCuentaEnPeriodo(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        Guid cuentaContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        // Suma todas las cuentas de movimiento que cuelgan de cuentaContableId (incluida ella misma).
        const string sql = """
            SELECT COALESCE(SUM(
              CASE
                WHEN pc.naturaleza = pca.naturaleza THEN (
                  CASE
                    WHEN COALESCE(v.saldo, 0) <> 0 THEN v.saldo
                    ELSE COALESCE(sc.saldo_final, 0)
                  END
                )
                ELSE -(
                  CASE
                    WHEN COALESCE(v.saldo, 0) <> 0 THEN v.saldo
                    ELSE COALESCE(sc.saldo_final, 0)
                  END
                )
              END
            ), 0)
            FROM v_con_cuenta_ancestro h
            JOIN con_plan_cuenta pca ON pca.cuenta_contable_id = h.ancestro_id
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = h.cuenta_contable_id
            LEFT JOIN v_con_saldo_cuenta_corte v
              ON v.cuenta_contable_id = h.cuenta_contable_id
             AND v.periodo_contable_id = @periodoContableId
            LEFT JOIN con_saldo_contable sc
              ON sc.cuenta_contable_id = h.cuenta_contable_id
             AND sc.periodo_contable_id = @periodoContableId
            WHERE h.ancestro_id = @cuentaContableId
              AND pc.movimiento = 1;
            """;

        return await tx.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new
            {
                periodoContableId = periodoContableId.ToString("D"),
                cuentaContableId = cuentaContableId.ToString("D"),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerPersonaIdDeUsuario(
        ITransaccionUnidadDeTrabajo tx,
        Guid usuarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = "SELECT persona_id FROM aud_usuario WHERE usuario_id = @usuarioId;";
        var valor = await tx.Conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            sql,
            new { usuarioId = usuarioId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(valor) ? null : Guid.Parse(valor);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerCuentaResultadoEjercicioId(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cuenta_contable_id
            FROM con_plan_cuenta
            WHERE codigo = '3603'
              AND movimiento = 1
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """;

        var valor = await tx.Conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            sql,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(valor) ? null : Guid.Parse(valor);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerPersonaIdDeDignatario(
        ITransaccionUnidadDeTrabajo tx,
        Guid dignatarioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT s.persona_id
            FROM gob_dignatario d
            JOIN per_socio s ON s.socio_id = d.socio_id
            WHERE d.dignatario_id = @dignatarioId
              AND d.cargo = 'REPRESENTANTE_LEGAL'
              AND d.cese IS NULL;
            """;

        var valor = await tx.Conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            sql,
            new { dignatarioId = dignatarioId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(valor) ? null : Guid.Parse(valor);
    }

    /// <inheritdoc />
    public async Task<EstructuraReporte?> ObtenerEstructuraPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT estructura_id AS EstructuraId,
                   ente_id AS EnteId,
                   codigo AS Codigo,
                   version_manual AS VersionManual,
                   formato AS Formato,
                   patron_nombre AS PatronNombre,
                   aplicabilidad AS Aplicabilidad,
                   requiere_estructura_id AS RequiereEstructuraId,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM rep_estructura_reporte
            WHERE estructura_id = @estructuraId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaEstructura>(new CommandDefinition(
            sql,
            new { estructuraId = estructuraId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MapearEstructura(fila);
    }

    /// <inheritdoc />
    public async Task<EstructuraReporte?> ObtenerEstructuraVigentePorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        const string sql = """
            SELECT estructura_id AS EstructuraId,
                   ente_id AS EnteId,
                   codigo AS Codigo,
                   version_manual AS VersionManual,
                   formato AS Formato,
                   patron_nombre AS PatronNombre,
                   aplicabilidad AS Aplicabilidad,
                   requiere_estructura_id AS RequiereEstructuraId,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM rep_estructura_reporte
            WHERE UPPER(codigo) = UPPER(@codigo)
              AND vigente_desde <= @fechaCorte
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fechaCorte)
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaEstructura>(new CommandDefinition(
            sql,
            new
            {
                codigo = codigo.Trim(),
                fechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MapearEstructura(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EstructuraReporte>> ListarEstructuras(
        ITransaccionUnidadDeTrabajo tx,
        string? codigoFiltro = null,
        bool soloVigentes = false,
        DateOnly? fechaReferencia = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT estructura_id AS EstructuraId,
                   ente_id AS EnteId,
                   codigo AS Codigo,
                   version_manual AS VersionManual,
                   formato AS Formato,
                   patron_nombre AS PatronNombre,
                   aplicabilidad AS Aplicabilidad,
                   requiere_estructura_id AS RequiereEstructuraId,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM rep_estructura_reporte
            WHERE (@codigo IS NULL OR UPPER(codigo) = UPPER(@codigo))
              AND (@soloVigentes = 0 OR (vigente_desde <= @fecha AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)))
            ORDER BY codigo ASC, vigente_desde DESC;
            """;

        var fechaTxt = (fechaReferencia ?? RelojNegocio.FechaActual(_reloj))
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var filas = await tx.Conexion.QueryAsync<FilaEstructura>(new CommandDefinition(
            sql,
            new
            {
                codigo = string.IsNullOrWhiteSpace(codigoFiltro) ? null : codigoFiltro.Trim(),
                soloVigentes = soloVigentes ? 1 : 0,
                fecha = fechaTxt,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(MapearEstructura)];
    }

    /// <inheritdoc />
    public async Task InsertarEstructura(
        ITransaccionUnidadDeTrabajo tx,
        EstructuraReporte estructura,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(estructura);

        const string sql = """
            INSERT INTO rep_estructura_reporte (
                estructura_id, ente_id, codigo, version_manual, formato,
                patron_nombre, aplicabilidad, requiere_estructura_id, vigente_desde, vigente_hasta
            ) VALUES (
                @estructuraId, @enteId, @codigo, @versionManual, @formato,
                @patronNombre, @aplicabilidad, @requiereEstructuraId, @vigenteDesde, @vigenteHasta
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                estructuraId = estructura.EstructuraId.ToString("D"),
                enteId = estructura.EnteId.ToString("D"),
                codigo = estructura.Codigo,
                versionManual = estructura.VersionManual,
                formato = estructura.FormatoComoTexto(),
                patronNombre = estructura.PatronNombre,
                aplicabilidad = estructura.AplicabilidadComoTexto(),
                requiereEstructuraId = estructura.RequiereEstructuraId?.ToString("D"),
                vigenteDesde = estructura.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                vigenteHasta = estructura.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task CerrarVigenciaEstructura(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE rep_estructura_reporte
            SET vigente_hasta = @vigenteHasta
            WHERE estructura_id = @estructuraId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                estructuraId = estructuraId.ToString("D"),
                vigenteHasta = vigenteHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task InsertarCampoEstructura(
        ITransaccionUnidadDeTrabajo tx,
        CampoEstructura campo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(campo);

        const string sql = """
            INSERT INTO rep_campo_estructura (
                campo_id, estructura_id, orden, nombre, dominio,
                longitud, obligatorio, origen, catalogo_id
            ) VALUES (
                @campoId, @estructuraId, @orden, @nombre, @dominio,
                @longitud, @obligatorio, @origen, @catalogoId
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                campoId = campo.CampoId.ToString("D"),
                estructuraId = campo.EstructuraId.ToString("D"),
                orden = campo.Orden,
                nombre = campo.Nombre,
                dominio = campo.DominioComoTexto(),
                longitud = campo.Longitud,
                obligatorio = campo.Obligatorio ? 1 : 0,
                origen = campo.Origen,
                catalogoId = campo.CatalogoId?.ToString("D"),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CampoEstructura>> ListarCamposEstructura(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT campo_id AS CampoId,
                   estructura_id AS EstructuraId,
                   orden AS Orden,
                   nombre AS Nombre,
                   dominio AS Dominio,
                   longitud AS Longitud,
                   obligatorio AS Obligatorio,
                   origen AS Origen,
                   catalogo_id AS CatalogoId
            FROM rep_campo_estructura
            WHERE estructura_id = @estructuraId
            ORDER BY orden ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCampo>(new CommandDefinition(
            sql,
            new { estructuraId = estructuraId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(MapearCampo)];
    }

    /// <inheritdoc />
    public async Task InsertarReglaCuadre(
        ITransaccionUnidadDeTrabajo tx,
        ReglaCuadre regla,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(regla);

        const string sql = """
            INSERT INTO rep_regla_cuadre (
                regla_cuadre_id, estructura_id, descripcion, cuenta_contable_id, filtro, tolerancia
            ) VALUES (
                @reglaCuadreId, @estructuraId, @descripcion, @cuentaContableId, @filtro, @tolerancia
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reglaCuadreId = regla.ReglaCuadreId.ToString("D"),
                estructuraId = regla.EstructuraId.ToString("D"),
                descripcion = regla.Descripcion,
                cuentaContableId = regla.CuentaContableId.ToString("D"),
                filtro = regla.Filtro,
                tolerancia = regla.ToleranciaCentavos,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReglaCuadre>> ListarReglasCuadre(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT regla_cuadre_id AS ReglaCuadreId,
                   estructura_id AS EstructuraId,
                   descripcion AS Descripcion,
                   cuenta_contable_id AS CuentaContableId,
                   filtro AS Filtro,
                   tolerancia AS Tolerancia
            FROM rep_regla_cuadre
            WHERE estructura_id = @estructuraId
            ORDER BY descripcion ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaReglaCuadre>(new CommandDefinition(
            sql,
            new { estructuraId = estructuraId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return
        [
            .. filas.Select(static f => ReglaCuadre.Reconstruir(
                Guid.Parse(f.ReglaCuadreId),
                Guid.Parse(f.EstructuraId),
                f.Descripcion,
                Guid.Parse(f.CuentaContableId),
                f.Filtro,
                f.Tolerancia)),
        ];
    }

    /// <inheritdoc />
    public async Task<ObligacionEstructuraInfo?> ObtenerObligacionParaEstructura(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        PeriodoContableInfo periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(periodo);

        const string sql = """
            SELECT o.obligacion_id AS ObligacionId,
                   o.codigo AS Codigo,
                   o.periodicidad AS Periodicidad,
                   o.dia_limite AS DiaLimite,
                   date(printf('%04d-%02d-01', @anio, @mes), '+1 month', '+' || (COALESCE(o.dia_limite, 15) - 1) || ' days') AS FechaLimite
            FROM rep_obligacion_reporte o
            WHERE o.estructura_id = @estructuraId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaObligacionEstructura>(new CommandDefinition(
            sql,
            new
            {
                estructuraId = estructuraId.ToString("D"),
                anio = periodo.Anio,
                mes = periodo.Mes,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        return new ObligacionEstructuraInfo(
            Guid.Parse(fila.ObligacionId),
            fila.Codigo,
            fila.Periodicidad,
            fila.DiaLimite,
            DateOnly.ParseExact(fila.FechaLimite, "yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public async Task<long> CalcularValorOperativoParaRegla(
        ITransaccionUnidadDeTrabajo tx,
        string codigoEstructura,
        ReglaCuadre regla,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(regla);

        var codigo = codigoEstructura.Trim().ToUpperInvariant();
        var periodoId = periodoContableId.ToString("D");

        if (string.Equals(codigo, "D01", StringComparison.Ordinal))
        {
            const string sqlD01 = """
                SELECT COALESCE(SUM(saldo_final), 0)
                FROM aho_corte_cuenta_ahorro
                WHERE periodo_contable_id = @periodoId
                  AND estado_cuenta <> 'CANCELADA';
                """;
            return await tx.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
                sqlD01,
                new { periodoId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        if (string.Equals(codigo, "C02", StringComparison.Ordinal))
        {
            var esProvision = regla.Descripcion.Contains("provision", StringComparison.OrdinalIgnoreCase);
            var sqlC02 = esProvision
                ? """
                  SELECT COALESCE(SUM(provision_constituida), 0)
                  FROM cre_corte_credito
                  WHERE periodo_contable_id = @periodoId
                    AND forma_cancelacion IS NULL;
                  """
                : """
                  SELECT COALESCE(SUM(saldo_total), 0)
                  FROM cre_corte_credito
                  WHERE periodo_contable_id = @periodoId
                    AND forma_cancelacion IS NULL;
                  """;

            return await tx.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
                sqlC02,
                new { periodoId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        // Para B11, S01, C01, OF01 u otras estructuras basadas en balance, el valor reportado sale del saldo contable.
        return await ObtenerSaldoContableCuentaEnPeriodo(tx, periodoContableId, regla.CuentaContableId, ct)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> ContarEstructurasObligatoriasSinAceptar(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COUNT(*)
            FROM rep_obligacion_reporte o
            JOIN con_periodo_contable p ON p.periodo_contable_id = @periodoContableId
            JOIN rep_estructura_reporte e ON e.estructura_id = o.estructura_id
            WHERE o.estructura_id IS NOT NULL
              AND e.aplicabilidad <> 'NO_APLICA'
              AND (o.periodicidad = 'MENSUAL'
                   OR (o.periodicidad = 'TRIMESTRAL' AND p.mes IN (3, 6, 9, 12))
                   OR (o.periodicidad = 'ANUAL' AND p.mes = 12))
              AND NOT EXISTS (
                SELECT 1
                FROM rep_reporte_emitido r
                WHERE r.estructura_id = o.estructura_id
                  AND r.fecha_corte = @fechaCorte
                  AND r.estado = 'ACEPTADO'
              );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new
            {
                periodoContableId = periodoContableId.ToString("D"),
                fechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ReporteEmitido?> ObtenerReporteEmitidoPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT reporte_emitido_id AS ReporteEmitidoId,
                   clase AS Clase,
                   tipo AS Tipo,
                   estructura_id AS EstructuraId,
                   tipo_estado AS TipoEstado,
                   obligacion_id AS ObligacionId,
                   periodo_contable_id AS PeriodoContableId,
                   fecha_corte AS FechaCorte,
                   version AS Version,
                   reemplaza_emision_id AS ReemplazaEmisionId,
                   generado AS Generado,
                   elaborado_por AS ElaboradoPor,
                   registros AS Registros,
                   es_carga_inicial AS EsCargaInicial,
                   archivo_id AS ArchivoId,
                   firmado_contador AS FirmadoContador,
                   firmado_representante AS FirmadoRepresentante,
                   sesion_id AS SesionId,
                   estado AS Estado,
                   enviado AS Enviado,
                   acuse_recibo AS AcuseRecibo,
                   acuse_archivo_id AS AcuseArchivoId
            FROM rep_reporte_emitido
            WHERE reporte_emitido_id = @reporteEmitidoId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaReporteEmitido>(new CommandDefinition(
            sql,
            new { reporteEmitidoId = reporteEmitidoId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var lineas = await ListarLineasReporteEmitido(tx, reporteEmitidoId, ct).ConfigureAwait(false);
        return MapearReporteEmitido(fila, lineas);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReporteEmitido>> ListarReportesEmitidos(
        ITransaccionUnidadDeTrabajo tx,
        Guid? periodoContableId = null,
        string? tipo = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT reporte_emitido_id AS ReporteEmitidoId,
                   clase AS Clase,
                   tipo AS Tipo,
                   estructura_id AS EstructuraId,
                   tipo_estado AS TipoEstado,
                   obligacion_id AS ObligacionId,
                   periodo_contable_id AS PeriodoContableId,
                   fecha_corte AS FechaCorte,
                   version AS Version,
                   reemplaza_emision_id AS ReemplazaEmisionId,
                   generado AS Generado,
                   elaborado_por AS ElaboradoPor,
                   registros AS Registros,
                   es_carga_inicial AS EsCargaInicial,
                   archivo_id AS ArchivoId,
                   firmado_contador AS FirmadoContador,
                   firmado_representante AS FirmadoRepresentante,
                   sesion_id AS SesionId,
                   estado AS Estado,
                   enviado AS Enviado,
                   acuse_recibo AS AcuseRecibo,
                   acuse_archivo_id AS AcuseArchivoId
            FROM rep_reporte_emitido
            WHERE (@periodoContableId IS NULL OR periodo_contable_id = @periodoContableId)
              AND (@tipo IS NULL OR tipo = @tipo)
            ORDER BY generado DESC, version DESC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaReporteEmitido>(new CommandDefinition(
            sql,
            new
            {
                periodoContableId = periodoContableId?.ToString("D"),
                tipo = string.IsNullOrWhiteSpace(tipo) ? null : tipo.Trim().ToUpperInvariant(),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(static f => MapearReporteEmitido(f, null))];
    }

    /// <inheritdoc />
    public async Task<bool> ExisteEstructuraAceptadaEnCorte(
        ITransaccionUnidadDeTrabajo tx,
        Guid estructuraId,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
              SELECT 1
              FROM rep_reporte_emitido
              WHERE estructura_id = @estructuraId
                AND fecha_corte = @fechaCorte
                AND estado = 'ACEPTADO'
            );
            """;

        var existe = await tx.Conexion.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new
            {
                estructuraId = estructuraId.ToString("D"),
                fechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return existe != 0L;
    }

    /// <inheritdoc />
    public async Task InsertarReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        ReporteEmitido reporte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(reporte);

        const string sql = """
            INSERT INTO rep_reporte_emitido (
                reporte_emitido_id, clase, tipo, estructura_id, tipo_estado,
                obligacion_id, periodo_contable_id, fecha_corte, version, reemplaza_emision_id,
                generado, elaborado_por, registros, es_carga_inicial, archivo_id,
                firmado_contador, firmado_representante, sesion_id, estado,
                enviado, acuse_recibo, acuse_archivo_id
            ) VALUES (
                @reporteEmitidoId, @clase, @tipo, @estructuraId, @tipoEstado,
                @obligacionId, @periodoContableId, @fechaCorte, @version, @reemplazaEmisionId,
                @generado, @elaboradoPor, @registros, @esCargaInicial, @archivoId,
                NULL, NULL, @sesionId, 'GENERADO',
                NULL, NULL, NULL
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reporteEmitidoId = reporte.ReporteEmitidoId.ToString("D"),
                clase = reporte.ClaseComoTexto(),
                tipo = reporte.TipoComoTexto(),
                estructuraId = reporte.EstructuraId?.ToString("D"),
                tipoEstado = reporte.TipoEstadoComoTexto(),
                obligacionId = reporte.ObligacionId?.ToString("D"),
                periodoContableId = reporte.PeriodoContableId.ToString("D"),
                fechaCorte = reporte.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                version = reporte.Version,
                reemplazaEmisionId = reporte.ReemplazaEmisionId?.ToString("D"),
                generado = reporte.GeneradoUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                elaboradoPor = reporte.ElaboradoPor.ToString("D"),
                registros = reporte.Registros,
                esCargaInicial = reporte.EsCargaInicial ? 1 : 0,
                archivoId = reporte.ArchivoId?.ToString("D"),
                sesionId = reporte.SesionId?.ToString("D"),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task InsertarLineaReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        LineaReporteEmitido linea,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(linea);

        const string sql = """
            INSERT INTO rep_reporte_emitido_linea (
                reporte_emitido_id, linea, tipo, cuenta_contable_id, indicador_id,
                regla_cuadre_id, transaccion_id, socio_id, valor, numerador,
                denominador, tasa, valor_contable, diferencia, umbral_aplicado, resultado
            ) VALUES (
                @reporteEmitidoId, @linea, @tipo, @cuentaContableId, @indicadorId,
                @reglaCuadreId, @transaccionId, @socioId, @valor, @numerador,
                @denominador, @tasa, @valorContable, @diferencia, @umbralAplicado, @resultado
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reporteEmitidoId = linea.ReporteEmitidoId.ToString("D"),
                linea = linea.Linea,
                tipo = linea.TipoComoTexto(),
                cuentaContableId = linea.CuentaContableId?.ToString("D"),
                indicadorId = linea.IndicadorId?.ToString("D"),
                reglaCuadreId = linea.ReglaCuadreId?.ToString("D"),
                transaccionId = linea.TransaccionId?.ToString("D"),
                socioId = linea.SocioId?.ToString("D"),
                valor = linea.ValorCentavos,
                numerador = linea.Numerador,
                denominador = linea.Denominador,
                tasa = linea.TasaMillonesimas,
                valorContable = linea.ValorContableCentavos,
                diferencia = linea.DiferenciaCentavos,
                umbralAplicado = linea.UmbralAplicadoCentavos,
                resultado = linea.ResultadoComoTexto(),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LineaReporteEmitido>> ListarLineasReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT reporte_emitido_id AS ReporteEmitidoId,
                   linea AS Linea,
                   tipo AS Tipo,
                   cuenta_contable_id AS CuentaContableId,
                   indicador_id AS IndicadorId,
                   regla_cuadre_id AS ReglaCuadreId,
                   transaccion_id AS TransaccionId,
                   socio_id AS SocioId,
                   valor AS Valor,
                   numerador AS Numerador,
                   denominador AS Denominador,
                   tasa AS Tasa,
                   valor_contable AS ValorContable,
                   diferencia AS Diferencia,
                   umbral_aplicado AS UmbralAplicado,
                   resultado AS Resultado
            FROM rep_reporte_emitido_linea
            WHERE reporte_emitido_id = @reporteEmitidoId
            ORDER BY linea ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaLineaReporte>(new CommandDefinition(
            sql,
            new { reporteEmitidoId = reporteEmitidoId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(MapearLinea)];
    }

    /// <inheritdoc />
    public async Task ActualizarEstadoValidado(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE rep_reporte_emitido
            SET estado = 'VALIDADO'
            WHERE reporte_emitido_id = @reporteEmitidoId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { reporteEmitidoId = reporteEmitidoId.ToString("D") },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarFirmaReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        Guid firmadoContador,
        Guid firmadoRepresentante,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE rep_reporte_emitido
            SET firmado_contador = @firmadoContador,
                firmado_representante = @firmadoRepresentante,
                estado = 'FIRMADO'
            WHERE reporte_emitido_id = @reporteEmitidoId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reporteEmitidoId = reporteEmitidoId.ToString("D"),
                firmadoContador = firmadoContador.ToString("D"),
                firmadoRepresentante = firmadoRepresentante.ToString("D"),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarEnvioReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        DateTimeOffset enviadoUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE rep_reporte_emitido
            SET enviado = @enviado,
                estado = 'ENVIADO'
            WHERE reporte_emitido_id = @reporteEmitidoId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reporteEmitidoId = reporteEmitidoId.ToString("D"),
                enviado = enviadoUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarAcuseReporteEmitido(
        ITransaccionUnidadDeTrabajo tx,
        Guid reporteEmitidoId,
        string estadoFinal,
        string acuseRecibo,
        Guid? acuseArchivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(estadoFinal);
        ArgumentException.ThrowIfNullOrWhiteSpace(acuseRecibo);

        const string sql = """
            UPDATE rep_reporte_emitido
            SET estado = @estadoFinal,
                acuse_recibo = @acuseRecibo,
                acuse_archivo_id = @acuseArchivoId
            WHERE reporte_emitido_id = @reporteEmitidoId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reporteEmitidoId = reporteEmitidoId.ToString("D"),
                estadoFinal,
                acuseRecibo,
                acuseArchivoId = acuseArchivoId?.ToString("D"),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static PeriodoContableInfo MapearPeriodo(FilaPeriodo fila) =>
        new(
            Guid.Parse(fila.PeriodoContableId),
            Guid.Parse(fila.EjercicioId),
            fila.Anio,
            fila.Mes,
            DateOnly.ParseExact(fila.FechaCorte, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            fila.Estado,
            string.IsNullOrWhiteSpace(fila.FechaValidacionB11)
                ? null
                : DateTimeOffset.Parse(fila.FechaValidacionB11, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));

    private static EstructuraReporte MapearEstructura(FilaEstructura fila)
    {
        var formato = EstructuraReporte.ParsearFormato(fila.Formato);
        var aplicabilidad = EstructuraReporte.ParsearAplicabilidad(fila.Aplicabilidad);

        return EstructuraReporte.Reconstruir(
            Guid.Parse(fila.EstructuraId),
            Guid.Parse(fila.EnteId),
            fila.Codigo,
            fila.VersionManual,
            formato.EsExito ? formato.Valor : FormatoEstructuraReporte.Zip,
            fila.PatronNombre,
            aplicabilidad.EsExito ? aplicabilidad.Valor : AplicabilidadEstructura.Integracion,
            string.IsNullOrWhiteSpace(fila.RequiereEstructuraId) ? null : Guid.Parse(fila.RequiereEstructuraId),
            DateOnly.ParseExact(fila.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(fila.VigenteHasta)
                ? null
                : DateOnly.ParseExact(fila.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    private static CampoEstructura MapearCampo(FilaCampo fila)
    {
        var dominio = CampoEstructura.ParsearDominio(fila.Dominio);
        return CampoEstructura.Reconstruir(
            Guid.Parse(fila.CampoId),
            Guid.Parse(fila.EstructuraId),
            fila.Orden,
            fila.Nombre,
            dominio.EsExito ? dominio.Valor : DominioCampoEstructura.Caracter,
            fila.Longitud,
            fila.Obligatorio != 0,
            fila.Origen,
            string.IsNullOrWhiteSpace(fila.CatalogoId) ? null : Guid.Parse(fila.CatalogoId));
    }

    private static ReporteEmitido MapearReporteEmitido(
        FilaReporteEmitido fila,
        IReadOnlyList<LineaReporteEmitido>? lineas)
    {
        TipoEstadoFinanciero? tipoEstado = null;
        if (!string.IsNullOrWhiteSpace(fila.TipoEstado))
        {
            var parsed = ReporteEmitido.ParsearTipoEstadoFinanciero(fila.TipoEstado);
            if (parsed.EsExito)
            {
                tipoEstado = parsed.Valor;
            }
        }

        var claseRes = ReporteEmitido.ParsearClase(fila.Clase);
        if (claseRes.EsFallo)
        {
            throw new InvalidOperationException($"Clase de reporte persistida inválida ('{fila.Clase}'): {claseRes.Error.Mensaje}");
        }

        var tipoRes = ReporteEmitido.ParsearTipo(fila.Tipo);
        if (tipoRes.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de reporte persistido inválido ('{fila.Tipo}'): {tipoRes.Error.Mensaje}");
        }

        var estadoRes = ReporteEmitido.ParsearEstado(fila.Estado);
        if (estadoRes.EsFallo)
        {
            throw new InvalidOperationException($"Estado de reporte persistido inválido ('{fila.Estado}'): {estadoRes.Error.Mensaje}");
        }

        return ReporteEmitido.Reconstruir(
            Guid.Parse(fila.ReporteEmitidoId),
            claseRes.Valor,
            tipoRes.Valor,
            string.IsNullOrWhiteSpace(fila.EstructuraId) ? null : Guid.Parse(fila.EstructuraId),
            tipoEstado,
            string.IsNullOrWhiteSpace(fila.ObligacionId) ? null : Guid.Parse(fila.ObligacionId),
            Guid.Parse(fila.PeriodoContableId),
            DateOnly.ParseExact(fila.FechaCorte, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            fila.Version,
            string.IsNullOrWhiteSpace(fila.ReemplazaEmisionId) ? null : Guid.Parse(fila.ReemplazaEmisionId),
            DateTimeOffset.Parse(fila.Generado, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            Guid.Parse(fila.ElaboradoPor),
            fila.Registros,
            fila.EsCargaInicial != 0,
            string.IsNullOrWhiteSpace(fila.ArchivoId) ? null : Guid.Parse(fila.ArchivoId),
            string.IsNullOrWhiteSpace(fila.FirmadoContador) ? null : Guid.Parse(fila.FirmadoContador),
            string.IsNullOrWhiteSpace(fila.FirmadoRepresentante) ? null : Guid.Parse(fila.FirmadoRepresentante),
            string.IsNullOrWhiteSpace(fila.SesionId) ? null : Guid.Parse(fila.SesionId),
            estadoRes.Valor,
            string.IsNullOrWhiteSpace(fila.Enviado)
                ? null
                : DateTimeOffset.Parse(fila.Enviado, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            fila.AcuseRecibo,
            string.IsNullOrWhiteSpace(fila.AcuseArchivoId) ? null : Guid.Parse(fila.AcuseArchivoId),
            lineas);
    }

    private static LineaReporteEmitido MapearLinea(FilaLineaReporte fila)
    {
        var tipo = fila.Tipo.ToUpperInvariant() switch
        {
            "CUENTA" => TipoLineaReporteEmitido.Cuenta,
            "INDICADOR" => TipoLineaReporteEmitido.Indicador,
            "OPERACION" => TipoLineaReporteEmitido.Operacion,
            "CUADRE" => TipoLineaReporteEmitido.Cuadre,
            _ => TipoLineaReporteEmitido.Cuenta,
        };

        ResultadoCuadreLinea? resultado = fila.Resultado?.ToUpperInvariant() switch
        {
            "CUADRA" => ResultadoCuadreLinea.Cuadra,
            "NO_CUADRA" => ResultadoCuadreLinea.NoCuadra,
            _ => null,
        };

        return new LineaReporteEmitido(
            Guid.Parse(fila.ReporteEmitidoId),
            fila.Linea,
            tipo,
            string.IsNullOrWhiteSpace(fila.CuentaContableId) ? null : Guid.Parse(fila.CuentaContableId),
            string.IsNullOrWhiteSpace(fila.IndicadorId) ? null : Guid.Parse(fila.IndicadorId),
            string.IsNullOrWhiteSpace(fila.ReglaCuadreId) ? null : Guid.Parse(fila.ReglaCuadreId),
            string.IsNullOrWhiteSpace(fila.TransaccionId) ? null : Guid.Parse(fila.TransaccionId),
            string.IsNullOrWhiteSpace(fila.SocioId) ? null : Guid.Parse(fila.SocioId),
            fila.Valor,
            fila.Numerador,
            fila.Denominador,
            fila.Tasa,
            fila.ValorContable,
            fila.Diferencia,
            fila.UmbralAplicado,
            resultado);
    }

    private sealed class FilaPeriodo
    {
        public string PeriodoContableId { get; init; } = string.Empty;
        public string EjercicioId { get; init; } = string.Empty;
        public int Anio { get; init; }
        public int Mes { get; init; }
        public string FechaCorte { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string? FechaValidacionB11 { get; init; }
    }

    private sealed class FilaSaldoCuenta
    {
        public string CuentaContableId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string Grupo { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public int Movimiento { get; init; }
        public long SaldoCentavos { get; init; }
    }

    private sealed class FilaFlujoEfectivo
    {
        public string CuentaContableId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string Actividad { get; init; } = string.Empty;
        public long SaldoInicialCentavos { get; init; }
        public long SaldoFinalCentavos { get; init; }
        public long VariacionCentavos { get; init; }
    }

    private sealed class FilaTotalesBalance
    {
        public long ActivoCentavos { get; init; }
        public long PasivoCentavos { get; init; }
        public long PatrimonioCentavos { get; init; }
        public long ResultadoEjercicioCentavos { get; init; }
    }

    private sealed class FilaEstructura
    {
        public string EstructuraId { get; init; } = string.Empty;
        public string EnteId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string VersionManual { get; init; } = string.Empty;
        public string Formato { get; init; } = string.Empty;
        public string PatronNombre { get; init; } = string.Empty;
        public string Aplicabilidad { get; init; } = string.Empty;
        public string? RequiereEstructuraId { get; init; }
        public string VigenteDesde { get; init; } = string.Empty;
        public string? VigenteHasta { get; init; }
    }

    private sealed class FilaCampo
    {
        public string CampoId { get; init; } = string.Empty;
        public string EstructuraId { get; init; } = string.Empty;
        public int Orden { get; init; }
        public string Nombre { get; init; } = string.Empty;
        public string Dominio { get; init; } = string.Empty;
        public int Longitud { get; init; }
        public int Obligatorio { get; init; }
        public string Origen { get; init; } = string.Empty;
        public string? CatalogoId { get; init; }
    }

    private sealed class FilaReglaCuadre
    {
        public string ReglaCuadreId { get; init; } = string.Empty;
        public string EstructuraId { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public string CuentaContableId { get; init; } = string.Empty;
        public string Filtro { get; init; } = string.Empty;
        public long Tolerancia { get; init; }
    }

    private sealed class FilaObligacionEstructura
    {
        public string ObligacionId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Periodicidad { get; init; } = string.Empty;
        public int? DiaLimite { get; init; }
        public string FechaLimite { get; init; } = string.Empty;
    }

    private sealed class FilaReporteEmitido
    {
        public string ReporteEmitidoId { get; init; } = string.Empty;
        public string Clase { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public string? EstructuraId { get; init; }
        public string? TipoEstado { get; init; }
        public string? ObligacionId { get; init; }
        public string PeriodoContableId { get; init; } = string.Empty;
        public string FechaCorte { get; init; } = string.Empty;
        public int Version { get; init; }
        public string? ReemplazaEmisionId { get; init; }
        public string Generado { get; init; } = string.Empty;
        public string ElaboradoPor { get; init; } = string.Empty;
        public int Registros { get; init; }
        public int EsCargaInicial { get; init; }
        public string? ArchivoId { get; init; }
        public string? FirmadoContador { get; init; }
        public string? FirmadoRepresentante { get; init; }
        public string? SesionId { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? Enviado { get; init; }
        public string? AcuseRecibo { get; init; }
        public string? AcuseArchivoId { get; init; }
    }

    private sealed class FilaLineaReporte
    {
        public string ReporteEmitidoId { get; init; } = string.Empty;
        public int Linea { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string? CuentaContableId { get; init; }
        public string? IndicadorId { get; init; }
        public string? ReglaCuadreId { get; init; }
        public string? TransaccionId { get; init; }
        public string? SocioId { get; init; }
        public long Valor { get; init; }
        public long? Numerador { get; init; }
        public long? Denominador { get; init; }
        public long? Tasa { get; init; }
        public long? ValorContable { get; init; }
        public long Diferencia { get; init; }
        public long? UmbralAplicado { get; init; }
        public string? Resultado { get; init; }
    }
}
