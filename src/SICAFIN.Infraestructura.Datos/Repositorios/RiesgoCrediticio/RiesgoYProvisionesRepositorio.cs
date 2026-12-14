using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RiesgoCrediticio;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RiesgoCrediticio;

/// <summary>
/// Repositorio Dapper del módulo Riesgo y provisiones sobre SQLite3MC
/// (<c>cre_corte_credito</c>, <c>cre_calificacion_activo</c>, <c>cre_informe_calificacion</c>,
/// <c>cre_informe_calificacion_linea</c>, <c>cre_castigo_credito</c>).
/// </summary>
public sealed class RiesgoYProvisionesRepositorio : IRiesgoYProvisionesRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores de tipo SQLite.</summary>
    public RiesgoYProvisionesRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<BandaProvisionVigente>> ListarBandasVigentes(
        ITransaccionUnidadDeTrabajo tx,
        string? tipoActivo,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT m.matriz_calificacion_id AS MatrizCalificacionId,
                   p.politica_provision_id AS PoliticaProvisionId,
                   m.tipo_activo AS TipoActivo,
                   m.segmento_id AS SegmentoId,
                   m.categoria AS Categoria,
                   m.metodo AS Metodo,
                   m.dias_desde AS DiasDesde,
                   m.dias_hasta AS DiasHasta,
                   m.pct_minimo AS PctMinimo,
                   m.pct_maximo AS PctMaximo,
                   p.pct_provision AS PctProvision,
                   p.resolucion_id AS ResolucionId,
                   p.vigente_desde AS VigenteDesde,
                   p.vigente_hasta AS VigenteHasta
            FROM cre_politica_provision p
            JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
            WHERE (@tipoActivo IS NULL OR m.tipo_activo = @tipoActivo)
              AND m.vigente_desde <= @fechaCorte
              AND (m.vigente_hasta IS NULL OR m.vigente_hasta >= @fechaCorte)
              AND p.vigente_desde <= @fechaCorte
              AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= @fechaCorte)
            ORDER BY m.tipo_activo, m.segmento_id, m.dias_desde, m.categoria, p.vigente_desde DESC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaBandaProvision>(
            new CommandDefinition(sql, new { tipoActivo, fechaCorte }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new BandaProvisionVigente(
                f.MatrizCalificacionId,
                f.PoliticaProvisionId,
                f.TipoActivo,
                f.SegmentoId,
                f.Categoria,
                f.Metodo,
                f.DiasDesde,
                f.DiasHasta,
                f.PctMinimo,
                f.PctMaximo,
                f.PctProvision,
                f.ResolucionId,
                f.VigenteDesde,
                f.VigenteHasta))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CreditoParaCorteDatos>> ListarCreditosVigentesParaCorte(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT c.credito_id AS CreditoId,
                   c.numero_operacion AS NumeroOperacion,
                   c.socio_id AS SocioId,
                   p.segmento_id AS SegmentoId,
                   s.codigo AS CodigoSegmento,
                   c.tipo_operacion AS TipoOperacion,
                   c.dias_mora AS DiasMora,
                   c.estado_cartera AS EstadoCartera,
                   c.saldo_capital AS SaldoCapitalCentavos,
                   c.capital_vencido AS CapitalVencidoCentavos,
                   c.interes_devengado AS InteresDevengadoCentavos,
                   c.interes_en_suspenso AS InteresEnSuspensoCentavos,
                   COALESCE((
                       SELECT SUM(cg.valor_cubierto)
                       FROM cre_credito_garantia cg
                       JOIN cre_garantia_real g ON g.garantia_id = cg.garantia_id
                       WHERE cg.credito_id = c.credito_id
                         AND g.tipo = 'A12'
                         AND cg.desde <= @fechaCorte
                         AND (cg.hasta IS NULL OR cg.hasta >= @fechaCorte)
                   ), 0) AS CoberturaAutoliquidableCentavos,
                   COALESCE((
                       SELECT SUM(cg.valor_cubierto)
                       FROM cre_credito_garantia cg
                       JOIN cre_garantia_real g ON g.garantia_id = cg.garantia_id
                       WHERE cg.credito_id = c.credito_id
                         AND g.tipo IN ('A13', 'A22')
                         AND cg.desde <= @fechaCorte
                         AND (cg.hasta IS NULL OR cg.hasta >= @fechaCorte)
                   ), 0) AS CoberturaHipotecariaCentavos,
                   COALESCE((
                       SELECT cc.provision_constituida
                       FROM cre_corte_credito cc
                       WHERE cc.credito_id = c.credito_id
                         AND cc.fecha_corte < @fechaCorte
                       ORDER BY cc.fecha_corte DESC
                       LIMIT 1
                   ), 0) AS ProvisionPreviaCentavos
            FROM cre_credito c
            JOIN cre_producto_credito p ON p.producto_id = c.producto_id
            JOIN cre_segmento_credito s ON s.segmento_id = p.segmento_id
            WHERE c.estado = 'VIGENTE'
              AND c.saldo_capital > 0
            ORDER BY c.numero_operacion;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCreditoParaCorte>(
            new CommandDefinition(sql, new { fechaCorte }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new CreditoParaCorteDatos(
                f.CreditoId,
                f.NumeroOperacion,
                f.SocioId,
                f.SegmentoId,
                f.CodigoSegmento,
                f.TipoOperacion,
                f.DiasMora,
                f.EstadoCartera,
                f.SaldoCapitalCentavos,
                f.CapitalVencidoCentavos,
                f.InteresDevengadoCentavos,
                f.InteresEnSuspensoCentavos,
                f.CoberturaAutoliquidableCentavos,
                f.CoberturaHipotecariaCentavos,
                f.ProvisionPreviaCentavos))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarOActualizarCorteCredito(
        ITransaccionUnidadDeTrabajo tx,
        CorteCreditoRegistro corte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(corte);

        const string sql = """
            INSERT INTO cre_corte_credito (
                credito_id,
                fecha_corte,
                periodo_contable_id,
                dias_mora,
                categoria,
                politica_provision_id,
                por_vencer,
                no_devenga,
                vencido,
                saldo_total,
                cuota_periodo,
                tipo_operacion,
                cobertura_autoliquidable,
                base_provision,
                provision_requerida,
                provision_constituida,
                interes_devengado,
                interes_en_suspenso,
                cobertura_hipotecaria
            ) VALUES (
                @CreditoId,
                @FechaCorte,
                @PeriodoContableId,
                @DiasMora,
                @Categoria,
                @PoliticaProvisionId,
                @PorVencerCentavos,
                @NoDevengaCentavos,
                @VencidoCentavos,
                @SaldoTotalCentavos,
                @CuotaPeriodoCentavos,
                @TipoOperacion,
                @CoberturaAutoliquidableCentavos,
                @BaseProvisionCentavos,
                @ProvisionRequeridaCentavos,
                @ProvisionConstituidaCentavos,
                @InteresDevengadoCentavos,
                @InteresEnSuspensoCentavos,
                @CoberturaHipotecariaCentavos
            )
            ON CONFLICT (credito_id, fecha_corte) DO UPDATE SET
                dias_mora = excluded.dias_mora,
                categoria = excluded.categoria,
                politica_provision_id = excluded.politica_provision_id,
                por_vencer = excluded.por_vencer,
                no_devenga = excluded.no_devenga,
                vencido = excluded.vencido,
                saldo_total = excluded.saldo_total,
                cuota_periodo = excluded.cuota_periodo,
                cobertura_autoliquidable = excluded.cobertura_autoliquidable,
                base_provision = excluded.base_provision,
                provision_requerida = excluded.provision_requerida,
                provision_constituida = excluded.provision_constituida,
                interes_devengado = excluded.interes_devengado,
                interes_en_suspenso = excluded.interes_en_suspenso,
                cobertura_hipotecaria = excluded.cobertura_hipotecaria;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, corte, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CorteCreditoRegistro>> ListarCortesPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cc.credito_id AS CreditoId,
                   cc.fecha_corte AS FechaCorte,
                   cc.periodo_contable_id AS PeriodoContableId,
                   cc.dias_mora AS DiasMora,
                   cc.categoria AS Categoria,
                   cc.politica_provision_id AS PoliticaProvisionId,
                   cc.por_vencer AS PorVencerCentavos,
                   cc.no_devenga AS NoDevengaCentavos,
                   cc.vencido AS VencidoCentavos,
                   cc.saldo_total AS SaldoTotalCentavos,
                   cc.cuota_periodo AS CuotaPeriodoCentavos,
                   cc.tipo_operacion AS TipoOperacion,
                   cc.cobertura_autoliquidable AS CoberturaAutoliquidableCentavos,
                   cc.cobertura_hipotecaria AS CoberturaHipotecariaCentavos,
                   cc.base_provision AS BaseProvisionCentavos,
                   cc.provision_requerida AS ProvisionRequeridaCentavos,
                   cc.provision_constituida AS ProvisionConstituidaCentavos,
                   cc.interes_devengado AS InteresDevengadoCentavos,
                   cc.interes_en_suspenso AS InteresEnSuspensoCentavos,
                   p.segmento_id AS SegmentoId,
                   s.codigo AS CodigoSegmento
            FROM cre_corte_credito cc
            JOIN cre_credito c ON c.credito_id = cc.credito_id
            JOIN cre_producto_credito p ON p.producto_id = c.producto_id
            JOIN cre_segmento_credito s ON s.segmento_id = p.segmento_id
            WHERE cc.fecha_corte = @fechaCorte
              AND cc.forma_cancelacion IS NULL
            ORDER BY s.codigo, cc.categoria, cc.credito_id;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCorteCredito>(
            new CommandDefinition(sql, new { fechaCorte }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new CorteCreditoRegistro(
                f.CreditoId,
                f.FechaCorte,
                f.PeriodoContableId,
                f.DiasMora,
                f.Categoria,
                f.PoliticaProvisionId,
                f.PorVencerCentavos,
                f.NoDevengaCentavos,
                f.VencidoCentavos,
                f.SaldoTotalCentavos,
                f.CuotaPeriodoCentavos,
                f.TipoOperacion,
                f.CoberturaAutoliquidableCentavos,
                f.CoberturaHipotecariaCentavos,
                f.BaseProvisionCentavos,
                f.ProvisionRequeridaCentavos,
                f.ProvisionConstituidaCentavos,
                f.InteresDevengadoCentavos,
                f.InteresEnSuspensoCentavos,
                f.SegmentoId,
                f.CodigoSegmento))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarCalificacionActivo(
        ITransaccionUnidadDeTrabajo tx,
        CalificacionActivoRegistro calificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(calificacion);

        const string sql = """
            INSERT INTO cre_calificacion_activo (
                calificacion_activo_id,
                periodo_contable_id,
                fecha_corte,
                tipo_activo,
                cuenta_contable_id,
                inversion_id,
                dacion_id,
                referencia,
                fecha_exigibilidad,
                dias_mora,
                categoria,
                politica_provision_id,
                exento,
                fundamento,
                saldo,
                provision_requerida,
                provision_constituida
            ) VALUES (
                @CalificacionActivoId,
                @PeriodoContableId,
                @FechaCorte,
                @TipoActivo,
                @CuentaContableId,
                @InversionId,
                @DacionId,
                @Referencia,
                @FechaExigibilidad,
                @DiasMora,
                @Categoria,
                @PoliticaProvisionId,
                @ExentoInt,
                @Fundamento,
                @SaldoCentavos,
                @ProvisionRequeridaCentavos,
                @ProvisionConstituidaCentavos
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    calificacion.CalificacionActivoId,
                    calificacion.PeriodoContableId,
                    calificacion.FechaCorte,
                    calificacion.TipoActivo,
                    calificacion.CuentaContableId,
                    calificacion.InversionId,
                    calificacion.DacionId,
                    calificacion.Referencia,
                    calificacion.FechaExigibilidad,
                    calificacion.DiasMora,
                    calificacion.Categoria,
                    calificacion.PoliticaProvisionId,
                    ExentoInt = calificacion.Exento ? 1 : 0,
                    calificacion.Fundamento,
                    calificacion.SaldoCentavos,
                    calificacion.ProvisionRequeridaCentavos,
                    calificacion.ProvisionConstituidaCentavos,
                },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CalificacionActivoRegistro>> ListarCalificacionesActivoPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT calificacion_activo_id AS CalificacionActivoId,
                   periodo_contable_id AS PeriodoContableId,
                   fecha_corte AS FechaCorte,
                   tipo_activo AS TipoActivo,
                   cuenta_contable_id AS CuentaContableId,
                   inversion_id AS InversionId,
                   dacion_id AS DacionId,
                   referencia AS Referencia,
                   fecha_exigibilidad AS FechaExigibilidad,
                   dias_mora AS DiasMora,
                   categoria AS Categoria,
                   politica_provision_id AS PoliticaProvisionId,
                   exento AS ExentoInt,
                   fundamento AS Fundamento,
                   saldo AS SaldoCentavos,
                   provision_requerida AS ProvisionRequeridaCentavos,
                   provision_constituida AS ProvisionConstituidaCentavos
            FROM cre_calificacion_activo
            WHERE fecha_corte = @fechaCorte
            ORDER BY tipo_activo, categoria, calificacion_activo_id;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCalificacionActivo>(
            new CommandDefinition(sql, new { fechaCorte }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas
            .Select(static f => new CalificacionActivoRegistro(
                f.CalificacionActivoId,
                f.PeriodoContableId,
                f.FechaCorte,
                f.TipoActivo,
                f.CuentaContableId,
                f.InversionId,
                f.DacionId,
                f.Referencia,
                f.FechaExigibilidad,
                f.DiasMora,
                f.Categoria,
                f.PoliticaProvisionId,
                f.ExentoInt != 0,
                f.Fundamento,
                f.SaldoCentavos,
                f.ProvisionRequeridaCentavos,
                f.ProvisionConstituidaCentavos))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarInformeCalificacion(
        ITransaccionUnidadDeTrabajo tx,
        InformeCalificacion informe,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(informe);

        const string sql = """
            INSERT INTO cre_informe_calificacion (
                informe_calificacion_id,
                periodo_contable_id,
                fecha_corte,
                elaborado_por,
                asiento_id,
                estado
            ) VALUES (
                @InformeCalificacionId,
                @PeriodoContableId,
                @FechaCorte,
                @ElaboradoPor,
                @AsientoId,
                @Estado
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    informe.InformeCalificacionId,
                    informe.PeriodoContableId,
                    informe.FechaCorte,
                    informe.ElaboradoPor,
                    informe.AsientoId,
                    Estado = informe.EstadoComoTexto(),
                },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task InsertarLineaInforme(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        LineaInformeCalificacion linea,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(linea);

        const string sql = """
            INSERT INTO cre_informe_calificacion_linea (
                informe_calificacion_id,
                renglon,
                tipo_activo,
                segmento_id,
                categoria,
                agrupacion,
                saldo,
                provision_requerida,
                provision_minima,
                provision_constituida,
                ajuste_requerido,
                diferencia
            ) VALUES (
                @InformeCalificacionId,
                @Renglon,
                @TipoActivo,
                @SegmentoId,
                @Categoria,
                @Agrupacion,
                @Saldo,
                @ProvisionRequerida,
                @ProvisionMinima,
                @ProvisionConstituida,
                @AjusteRequerido,
                @Diferencia
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    InformeCalificacionId = informeCalificacionId,
                    linea.Renglon,
                    linea.TipoActivo,
                    linea.SegmentoId,
                    linea.Categoria,
                    linea.Agrupacion,
                    Saldo = linea.Saldo.Centavos,
                    ProvisionRequerida = linea.ProvisionRequerida.Centavos,
                    ProvisionMinima = linea.ProvisionMinima.Centavos,
                    ProvisionConstituida = linea.ProvisionConstituida.Centavos,
                    AjusteRequerido = linea.AjusteRequerido.Centavos,
                    Diferencia = linea.Diferencia.Centavos,
                },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<InformeCalificacion?> ObtenerInformePorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT informe_calificacion_id AS InformeCalificacionId,
                   periodo_contable_id AS PeriodoContableId,
                   fecha_corte AS FechaCorte,
                   elaborado_por AS ElaboradoPor,
                   firmado_representante AS FirmadoRepresentante,
                   resolucion_directivo_id AS ResolucionDirectivoId,
                   resolucion_control_id AS ResolucionControlId,
                   archivo_id AS ArchivoId,
                   asiento_id AS AsientoId,
                   estado AS Estado,
                   fecha_presentacion AS FechaPresentacion,
                   recomendaciones AS Recomendaciones
            FROM cre_informe_calificacion
            WHERE informe_calificacion_id = @informeCalificacionId
            LIMIT 1;
            """;

        var cabecera = await tx.Conexion.QuerySingleOrDefaultAsync<FilaInforme>(
            new CommandDefinition(sql, new { informeCalificacionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return cabecera is null ? null : await CompletarInformeAsync(tx, cabecera, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<InformeCalificacion?> ObtenerInformePorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT informe_calificacion_id AS InformeCalificacionId,
                   periodo_contable_id AS PeriodoContableId,
                   fecha_corte AS FechaCorte,
                   elaborado_por AS ElaboradoPor,
                   firmado_representante AS FirmadoRepresentante,
                   resolucion_directivo_id AS ResolucionDirectivoId,
                   resolucion_control_id AS ResolucionControlId,
                   archivo_id AS ArchivoId,
                   asiento_id AS AsientoId,
                   estado AS Estado,
                   fecha_presentacion AS FechaPresentacion,
                   recomendaciones AS Recomendaciones
            FROM cre_informe_calificacion
            WHERE fecha_corte = @fechaCorte
            LIMIT 1;
            """;

        var cabecera = await tx.Conexion.QuerySingleOrDefaultAsync<FilaInforme>(
            new CommandDefinition(sql, new { fechaCorte }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return cabecera is null ? null : await CompletarInformeAsync(tx, cabecera, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarAsientoInforme(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        Guid asientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_informe_calificacion
            SET asiento_id = @asientoId
            WHERE informe_calificacion_id = @informeCalificacionId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { informeCalificacionId, asientoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AprobarInforme(
        ITransaccionUnidadDeTrabajo tx,
        InformeCalificacion informe,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(informe);

        const string sql = """
            UPDATE cre_informe_calificacion
            SET firmado_representante = @FirmadoRepresentante,
                resolucion_directivo_id = @ResolucionDirectivoId,
                resolucion_control_id = @ResolucionControlId,
                archivo_id = @ArchivoId,
                asiento_id = @AsientoId,
                recomendaciones = @Recomendaciones,
                estado = 'APROBADO'
            WHERE informe_calificacion_id = @InformeCalificacionId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    informe.InformeCalificacionId,
                    informe.FirmadoRepresentante,
                    informe.ResolucionDirectivoId,
                    informe.ResolucionControlId,
                    informe.ArchivoId,
                    informe.AsientoId,
                    informe.Recomendaciones,
                },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task PresentarInforme(
        ITransaccionUnidadDeTrabajo tx,
        Guid informeCalificacionId,
        DateOnly fechaPresentacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_informe_calificacion
            SET fecha_presentacion = @fechaPresentacion,
                estado = 'PRESENTADO'
            WHERE informe_calificacion_id = @informeCalificacionId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { informeCalificacionId, fechaPresentacion }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<string?> ObtenerTipoOrganoDeResolucion(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT o.tipo
            FROM gob_resolucion_organo r
            JOIN gob_sesion s ON s.sesion_id = r.sesion_id
            JOIN gob_organo o ON o.organo_id = s.organo_id
            WHERE r.resolucion_id = @resolucionId
            LIMIT 1;
            """;

        return await tx.Conexion.ExecuteScalarAsync<string?>(
            new CommandDefinition(sql, new { resolucionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<AsientoProvisionResumen?> ObtenerAsientoProvision(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT asiento_id AS AsientoId,
                   estado AS Estado,
                   tipo AS Tipo,
                   total_debe AS TotalDebeCentavos
            FROM con_asiento_contable
            WHERE asiento_id = @asientoId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaAsientoProvisionResumen>(
            new CommandDefinition(sql, new { asientoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new AsientoProvisionResumen(
                fila.AsientoId,
                fila.Estado,
                fila.Tipo,
                fila.TotalDebeCentavos);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerCuentaContableMovimientoPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlExacta = """
            SELECT cuenta_contable_id
            FROM con_plan_cuenta
            WHERE codigo = @codigo
              AND movimiento = 1
              AND vigente_desde <= @fecha
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)
            ORDER BY vigente_desde DESC
            LIMIT 1;
            """;

        var exacta = await tx.Conexion.ExecuteScalarAsync<Guid?>(
            new CommandDefinition(sqlExacta, new { codigo, fecha }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        if (exacta.HasValue)
        {
            return exacta;
        }

        // Soporte multi-caja para planes con auxiliares (ej. 110105 -> 11010505): resuelve únicamente si existe
        // una cuenta auxiliar imputable unívoca bajo el prefijo normativo.
        const string sqlAuxiliares = """
            SELECT cuenta_contable_id
            FROM con_plan_cuenta
            WHERE codigo LIKE @prefijo
              AND movimiento = 1
              AND usada_por_caja = 1
              AND vigente_desde <= @fecha
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)
            ORDER BY vigente_desde DESC, codigo ASC
            LIMIT 2;
            """;

        var auxiliares = (await tx.Conexion.QueryAsync<Guid>(
            new CommandDefinition(sqlAuxiliares, new { prefijo = $"{codigo}%", fecha }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false)).AsList();

        return auxiliares.Count == 1 ? auxiliares[0] : null;
    }

    /// <inheritdoc />
    public async Task<CreditoParaCastigoDatos?> ObtenerCreditoParaCastigo(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT c.credito_id AS CreditoId,
                   c.numero_operacion AS NumeroOperacion,
                   c.socio_id AS SocioId,
                   p.segmento_id AS SegmentoId,
                   s.codigo AS CodigoSegmento,
                   c.estado AS Estado,
                   c.estado_cartera AS EstadoCartera,
                   c.dias_mora AS DiasMora,
                   c.saldo_capital AS SaldoCapitalCentavos,
                   c.interes_devengado AS InteresDevengadoCentavos,
                   (SELECT cc.categoria
                    FROM cre_corte_credito cc
                    WHERE cc.credito_id = c.credito_id
                    ORDER BY cc.fecha_corte DESC
                    LIMIT 1) AS CategoriaUltimoCorte,
                   (SELECT cc.saldo_total
                    FROM cre_corte_credito cc
                    WHERE cc.credito_id = c.credito_id
                    ORDER BY cc.fecha_corte DESC
                    LIMIT 1) AS SaldoUltimoCorteCentavos,
                   (SELECT cc.provision_constituida
                    FROM cre_corte_credito cc
                    WHERE cc.credito_id = c.credito_id
                    ORDER BY cc.fecha_corte DESC
                    LIMIT 1) AS ProvisionConstituidaUltimoCorteCentavos,
                   (SELECT cc.fecha_corte
                    FROM cre_corte_credito cc
                    WHERE cc.credito_id = c.credito_id
                    ORDER BY cc.fecha_corte DESC
                    LIMIT 1) AS FechaUltimoCorte
            FROM cre_credito c
            JOIN cre_producto_credito p ON p.producto_id = c.producto_id
            JOIN cre_segmento_credito s ON s.segmento_id = p.segmento_id
            WHERE c.credito_id = @creditoId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCreditoParaCastigo>(
            new CommandDefinition(sql, new { creditoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new CreditoParaCastigoDatos(
                fila.CreditoId,
                fila.NumeroOperacion,
                fila.SocioId,
                fila.SegmentoId,
                fila.CodigoSegmento,
                fila.Estado,
                fila.EstadoCartera,
                fila.DiasMora,
                fila.SaldoCapitalCentavos,
                fila.InteresDevengadoCentavos,
                fila.CategoriaUltimoCorte,
                fila.SaldoUltimoCorteCentavos,
                fila.ProvisionConstituidaUltimoCorteCentavos,
                fila.FechaUltimoCorte);
    }

    /// <inheritdoc />
    public async Task InsertarCastigoCredito(
        ITransaccionUnidadDeTrabajo tx,
        CastigoCreditoRegistro castigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(castigo);

        const string sql = """
            INSERT INTO cre_castigo_credito (
                castigo_id,
                credito_id,
                fecha,
                capital,
                intereses,
                resolucion_id,
                asiento_id
            ) VALUES (
                @CastigoId,
                @CreditoId,
                @Fecha,
                @CapitalCentavos,
                @InteresesCentavos,
                @ResolucionId,
                @AsientoId
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, castigo, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task MarcarCreditoCastigado(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        long interesRegularizadoCentavos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_credito
            SET estado = 'CASTIGADO',
                estado_cartera = 'CASTIGADA',
                saldo_capital = 0,
                capital_vencido = 0,
                interes_devengado = 0,
                interes_en_suspenso = interes_en_suspenso + @interesRegularizadoCentavos
            WHERE credito_id = @creditoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { creditoId, interesRegularizadoCentavos }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarCorteCastigoSiExiste(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        DateOnly fechaUltimoCorte,
        long valorCastigadoCentavos,
        DateOnly fechaCastigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cre_corte_credito
            SET valor_castigado = @valorCastigadoCentavos,
                fecha_castigo = @fechaCastigo
            WHERE credito_id = @creditoId
              AND fecha_corte = @fechaUltimoCorte
              AND categoria = 'E'
              AND (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = cre_corte_credito.periodo_contable_id) = 'ABIERTO';
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { creditoId, fechaUltimoCorte, valorCastigadoCentavos, fechaCastigo },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteReglaMatrizContable(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        string componente,
        Guid? segmentoId,
        string estadoCartera,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COUNT(1)
            FROM con_matriz_contable
            WHERE tipo_id = @tipoId
              AND (componente IS NULL OR componente = @componente)
              AND (segmento_id IS NULL OR segmento_id = @segmentoId)
              AND (estado_cartera IS NULL OR estado_cartera = @estadoCartera)
              AND vigente_desde <= @fecha;
            """;

        var count = await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                sql,
                new { tipoId, componente, segmentoId, estadoCartera, fecha },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);

        return count > 0;
    }

    /// <inheritdoc />
    public async Task<(Guid CuentaDebeId, Guid CuentaHaberId)?> ObtenerCuentasProvisionDesdeMatriz(
        ITransaccionUnidadDeTrabajo tx,
        Guid segmentoId,
        DateOnly fechaCorte,
        bool esLiberacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cuenta_debe_id AS CuentaDebeId,
                   cuenta_haber_id AS CuentaHaberId
            FROM con_matriz_contable
            WHERE componente = @componente
              AND (segmento_id = @segmentoId OR segmento_id IS NULL)
              AND vigente_desde <= @fechaCorte
            ORDER BY CASE WHEN segmento_id = @segmentoId THEN 0 ELSE 1 END,
                     vigente_desde DESC
            LIMIT 1;
            """;

        var componente = esLiberacion ? "LIBERACION_PROVISION" : "PROVISION";
        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaParCuentasMatriz>(
            new CommandDefinition(
                sql,
                new { componente, segmentoId, fechaCorte },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);

        if (fila is null && esLiberacion)
        {
            var constitucion = await tx.Conexion.QuerySingleOrDefaultAsync<FilaParCuentasMatriz>(
                new CommandDefinition(
                    sql,
                    new { componente = "PROVISION", segmentoId, fechaCorte },
                    tx.Transaccion,
                    cancellationToken: ct))
                .ConfigureAwait(false);
            return constitucion is null ? null : (constitucion.CuentaHaberId, constitucion.CuentaDebeId);
        }

        return fila is null ? null : (fila.CuentaDebeId, fila.CuentaHaberId);
    }

    /// <inheritdoc />
    public async Task<CastigoParaRecuperacionDatos?> ObtenerCastigoParaRecuperacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cc.castigo_id AS CastigoId,
                   c.credito_id AS CreditoId,
                   c.numero_operacion AS NumeroOperacion,
                   c.socio_id AS SocioId,
                   c.estado AS EstadoCredito,
                   cc.capital AS CapitalCastigadoCentavos,
                   COALESCE((
                       SELECT SUM(d.haber)
                       FROM con_asiento_detalle d
                       JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
                       JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
                       WHERE a.estado = 'APROBADO'
                         AND pc.codigo = '710310'
                         AND d.referencia = ('RECUP-CASTIGO:' || c.numero_operacion)
                   ), 0) AS CapitalRecuperadoPrevioCentavos
            FROM cre_castigo_credito cc
            JOIN cre_credito c ON c.credito_id = cc.credito_id
            WHERE cc.credito_id = @creditoId
            ORDER BY cc.fecha DESC, cc.castigo_id DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCastigoRecuperacion>(
            new CommandDefinition(sql, new { creditoId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new CastigoParaRecuperacionDatos(
                fila.CastigoId,
                fila.CreditoId,
                fila.NumeroOperacion,
                fila.SocioId,
                fila.EstadoCredito,
                fila.CapitalCastigadoCentavos,
                fila.CapitalRecuperadoPrevioCentavos);
    }

    private static async Task<InformeCalificacion> CompletarInformeAsync(
        ITransaccionUnidadDeTrabajo tx,
        FilaInforme cabecera,
        CancellationToken ct)
    {
        const string sqlLineas = """
            SELECT renglon AS Renglon,
                   tipo_activo AS TipoActivo,
                   segmento_id AS SegmentoId,
                   categoria AS Categoria,
                   agrupacion AS Agrupacion,
                   saldo AS Saldo,
                   provision_requerida AS ProvisionRequerida,
                   provision_minima AS ProvisionMinima,
                   provision_constituida AS ProvisionConstituida,
                   ajuste_requerido AS AjusteRequerido,
                   diferencia AS Diferencia
            FROM cre_informe_calificacion_linea
            WHERE informe_calificacion_id = @InformeCalificacionId
            ORDER BY renglon;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaLineaInforme>(
            new CommandDefinition(sqlLineas, new { cabecera.InformeCalificacionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var lineas = filas
            .Select(static f => new LineaInformeCalificacion(
                f.Renglon,
                f.TipoActivo,
                f.SegmentoId,
                f.Categoria,
                f.Agrupacion,
                Dinero.DeCentavos(f.Saldo),
                Dinero.DeCentavos(f.ProvisionRequerida),
                Dinero.DeCentavos(f.ProvisionMinima),
                Dinero.DeCentavos(f.ProvisionConstituida),
                Dinero.DeCentavos(f.AjusteRequerido),
                Dinero.DeCentavos(f.Diferencia)))
            .ToArray();

        return InformeCalificacion.Rehidratar(
            cabecera.InformeCalificacionId,
            cabecera.PeriodoContableId,
            cabecera.FechaCorte,
            cabecera.ElaboradoPor,
            InformeCalificacion.ParsearEstado(cabecera.Estado),
            cabecera.FirmadoRepresentante,
            cabecera.ResolucionDirectivoId,
            cabecera.ResolucionControlId,
            cabecera.ArchivoId,
            cabecera.AsientoId,
            cabecera.FechaPresentacion,
            cabecera.Recomendaciones,
            lineas);
    }

    private sealed class FilaBandaProvision
    {
        public Guid MatrizCalificacionId { get; init; }
        public Guid PoliticaProvisionId { get; init; }
        public string TipoActivo { get; init; } = string.Empty;
        public Guid? SegmentoId { get; init; }
        public string Categoria { get; init; } = string.Empty;
        public string Metodo { get; init; } = string.Empty;
        public int? DiasDesde { get; init; }
        public int? DiasHasta { get; init; }
        public long PctMinimo { get; init; }
        public long PctMaximo { get; init; }
        public long PctProvision { get; init; }
        public Guid? ResolucionId { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
    }

    private sealed class FilaCalificacionActivo
    {
        public Guid CalificacionActivoId { get; init; }
        public Guid PeriodoContableId { get; init; }
        public DateOnly FechaCorte { get; init; }
        public string TipoActivo { get; init; } = string.Empty;
        public Guid CuentaContableId { get; init; }
        public Guid? InversionId { get; init; }
        public Guid? DacionId { get; init; }
        public string? Referencia { get; init; }
        public DateOnly? FechaExigibilidad { get; init; }
        public int DiasMora { get; init; }
        public string Categoria { get; init; } = string.Empty;
        public Guid PoliticaProvisionId { get; init; }
        public int ExentoInt { get; init; }
        public string? Fundamento { get; init; }
        public long SaldoCentavos { get; init; }
        public long ProvisionRequeridaCentavos { get; init; }
        public long ProvisionConstituidaCentavos { get; init; }
    }

    private sealed class FilaInforme
    {
        public Guid InformeCalificacionId { get; init; }
        public Guid PeriodoContableId { get; init; }
        public DateOnly FechaCorte { get; init; }
        public Guid ElaboradoPor { get; init; }
        public Guid? FirmadoRepresentante { get; init; }
        public Guid? ResolucionDirectivoId { get; init; }
        public Guid? ResolucionControlId { get; init; }
        public Guid? ArchivoId { get; init; }
        public Guid? AsientoId { get; init; }
        public string Estado { get; init; } = string.Empty;
        public DateOnly? FechaPresentacion { get; init; }
        public string? Recomendaciones { get; init; }
    }

    private sealed class FilaLineaInforme
    {
        public int Renglon { get; init; }
        public string TipoActivo { get; init; } = string.Empty;
        public Guid? SegmentoId { get; init; }
        public string? Categoria { get; init; }
        public string Agrupacion { get; init; } = string.Empty;
        public long Saldo { get; init; }
        public long ProvisionRequerida { get; init; }
        public long ProvisionMinima { get; init; }
        public long ProvisionConstituida { get; init; }
        public long AjusteRequerido { get; init; }
        public long Diferencia { get; init; }
    }

    private sealed class FilaCreditoParaCorte
    {
        public Guid CreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SocioId { get; init; }
        public Guid SegmentoId { get; init; }
        public string CodigoSegmento { get; init; } = string.Empty;
        public string TipoOperacion { get; init; } = string.Empty;
        public int DiasMora { get; init; }
        public string EstadoCartera { get; init; } = string.Empty;
        public long SaldoCapitalCentavos { get; init; }
        public long CapitalVencidoCentavos { get; init; }
        public long InteresDevengadoCentavos { get; init; }
        public long InteresEnSuspensoCentavos { get; init; }
        public long CoberturaAutoliquidableCentavos { get; init; }
        public long CoberturaHipotecariaCentavos { get; init; }
        public long ProvisionPreviaCentavos { get; init; }
    }

    private sealed class FilaCorteCredito
    {
        public Guid CreditoId { get; init; }
        public DateOnly FechaCorte { get; init; }
        public Guid PeriodoContableId { get; init; }
        public int DiasMora { get; init; }
        public string Categoria { get; init; } = string.Empty;
        public Guid PoliticaProvisionId { get; init; }
        public long PorVencerCentavos { get; init; }
        public long NoDevengaCentavos { get; init; }
        public long VencidoCentavos { get; init; }
        public long SaldoTotalCentavos { get; init; }
        public long CuotaPeriodoCentavos { get; init; }
        public string TipoOperacion { get; init; } = string.Empty;
        public long CoberturaAutoliquidableCentavos { get; init; }
        public long CoberturaHipotecariaCentavos { get; init; }
        public long BaseProvisionCentavos { get; init; }
        public long ProvisionRequeridaCentavos { get; init; }
        public long ProvisionConstituidaCentavos { get; init; }
        public long InteresDevengadoCentavos { get; init; }
        public long InteresEnSuspensoCentavos { get; init; }
        public Guid SegmentoId { get; init; }
        public string CodigoSegmento { get; init; } = string.Empty;
    }

    private sealed class FilaAsientoProvisionResumen
    {
        public Guid AsientoId { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public long TotalDebeCentavos { get; init; }
    }

    private sealed class FilaCreditoParaCastigo
    {
        public Guid CreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SocioId { get; init; }
        public Guid SegmentoId { get; init; }
        public string CodigoSegmento { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string EstadoCartera { get; init; } = string.Empty;
        public int DiasMora { get; init; }
        public long SaldoCapitalCentavos { get; init; }
        public long InteresDevengadoCentavos { get; init; }
        public string? CategoriaUltimoCorte { get; init; }
        public long? SaldoUltimoCorteCentavos { get; init; }
        public long? ProvisionConstituidaUltimoCorteCentavos { get; init; }
        public DateOnly? FechaUltimoCorte { get; init; }
    }

    private sealed class FilaParCuentasMatriz
    {
        public Guid CuentaDebeId { get; init; }
        public Guid CuentaHaberId { get; init; }
    }

    private sealed class FilaCastigoRecuperacion
    {
        public Guid CastigoId { get; init; }
        public Guid CreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SocioId { get; init; }
        public string EstadoCredito { get; init; } = string.Empty;
        public long CapitalCastigadoCentavos { get; init; }
        public long CapitalRecuperadoPrevioCentavos { get; init; }
    }
}
