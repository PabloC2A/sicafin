using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ProcesosProgramados;

/// <summary>Repositorio SQL directo con Dapper para los procesos programados <c>D15</c> (<c>ADR-035</c>).</summary>
public sealed class ProcesosProgramadosRepositorio : IProcesosProgramadosRepositorio
{
    public ProcesosProgramadosRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyList<CuentaAhorro>> ListarCuentasActivasParaInactivacion(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT cuenta_ahorro_id AS CuentaAhorroId,
                   socio_id AS SocioId,
                   numero_cuenta AS NumeroCuenta,
                   tipo_cuenta AS TipoCuenta,
                   tipo_deposito AS TipoDeposito,
                   fecha_apertura AS FechaApertura,
                   saldo_contable AS SaldoContable,
                   saldo_bloqueado AS SaldoBloqueado,
                   interes_acumulado AS InteresAcumulado,
                   saldo_promedio_mes AS SaldoPromedioMes,
                   fecha_ultimo_movimiento AS FechaUltimoMovimiento,
                   estado AS Estado,
                   fecha_cierre AS FechaCierre,
                   causal_cierre AS CausalCierre
            FROM aho_cuenta_ahorro
            WHERE estado = 'ACTIVA'
            ORDER BY cuenta_ahorro_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCuenta>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return filas.Select(f => CuentaAhorro.Reconstruir(
            f.CuentaAhorroId,
            f.SocioId,
            f.NumeroCuenta,
            f.TipoCuenta,
            f.TipoDeposito,
            f.FechaApertura,
            Dinero.DeCentavos(f.SaldoContable),
            Dinero.DeCentavos(f.SaldoBloqueado),
            Dinero.DeCentavos(f.InteresAcumulado),
            Dinero.DeCentavos(f.SaldoPromedioMes),
            f.FechaUltimoMovimiento,
            EstadoCuentaAhorro.Activa,
            f.FechaCierre,
            f.CausalCierre,
            productoId: null,
            ultimaSecuenciaMovimiento: 0,
            saldosComponentes: [])).ToArray();
    }

    /// <inheritdoc />
    public async Task ActualizarEstadoCuentaAhorro(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        string estado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            UPDATE aho_cuenta_ahorro
            SET estado = @estado
            WHERE cuenta_ahorro_id = @cuentaAhorroId;
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { cuentaAhorroId, estado }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerInstitucionUnicaId(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = "SELECT institucion_id FROM reg_institucion LIMIT 1;";
        return await ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(tx, sql, ct: ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GrupoCaja>> ListarGruposCaja(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT grupo_id AS GrupoId,
                   codigo AS Codigo,
                   activos_desde AS ActivosDesde,
                   activos_hasta AS ActivosHasta,
                   vocales_directivo AS VocalesDirectivo,
                   vocales_control AS VocalesControl,
                   regimen_prevencion AS RegimenPrevencion
            FROM reg_grupo_caja
            ORDER BY activos_desde ASC, grupo_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaGrupo>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        var resultado = new List<GrupoCaja>();
        foreach (var f in filas)
        {
            var creado = GrupoCaja.Crear(
                f.GrupoId,
                f.Codigo,
                Dinero.DeCentavos(f.ActivosDesde),
                f.ActivosHasta.HasValue ? Dinero.DeCentavos(f.ActivosHasta.Value) : null,
                f.VocalesDirectivo,
                f.VocalesControl,
                f.RegimenPrevencion,
                []);
            if (creado.EsExito)
            {
                resultado.Add(creado.Valor);
            }
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task<long> CalcularActivosTotalesAlCorte(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT CAST(COALESCE(SUM(d.debe - d.haber), 0) AS INTEGER)
            FROM con_asiento_detalle d
            JOIN con_asiento_contable a ON a.asiento_id = d.asiento_id
            JOIN con_plan_cuenta c ON c.cuenta_contable_id = d.cuenta_contable_id
            WHERE a.estado = 'APROBADO'
              AND a.fecha <= @fechaCorte
              AND c.codigo LIKE '1%';
            """;
        var total = await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { fechaCorte }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return Math.Max(0L, total);
    }

    /// <inheritdoc />
    public async Task RegistrarHistorialGrupo(
        ITransaccionUnidadDeTrabajo tx,
        HistorialGrupoEntrada entrada,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(entrada);

        const string sql = """
            INSERT INTO reg_historial_grupo (
                institucion_id, fecha_corte, grupo_id, activos_totales, segmento_sfps, asiento_cierre_id
            ) VALUES (
                @InstitucionId, @FechaCorte, @GrupoId, @ActivosTotalesCentavos, @SegmentoSfps, @AsientoCierreId
            )
            ON CONFLICT(institucion_id, fecha_corte) DO UPDATE SET
                grupo_id = excluded.grupo_id,
                activos_totales = excluded.activos_totales,
                segmento_sfps = excluded.segmento_sfps,
                asiento_cierre_id = excluded.asiento_cierre_id;
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, entrada, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerSenalAlertaParaTopeActivos(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT senal_id
            FROM pla_senal_alerta
            ORDER BY CASE
                WHEN codigo = 'TOPE_ACTIVOS' THEN 0
                WHEN codigo = 'RECHAZO_TOPE_RESU' THEN 1
                ELSE 2
            END, codigo ASC
            LIMIT 1;
            """;
        return await ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(tx, sql, ct: ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReglaCumplimientoConParametro>> ListarReglasParaEvaluacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid? grupoVigenteId,
        string? momento,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT r.regla_id AS ReglaId,
                   r.articulo_id AS ArticuloId,
                   r.parametro_id AS ParametroId,
                   r.grupo_id AS GrupoId,
                   r.codigo AS Codigo,
                   r.descripcion AS Descripcion,
                   r.tipo_control AS TipoControl,
                   r.momento AS Momento,
                   r.expresion AS Expresion,
                   r.severidad AS Severidad,
                   p.codigo AS CodigoParametro,
                   COALESCE(
                       (SELECT pv.valor
                        FROM reg_parametro_normativo pv
                        WHERE pv.codigo = p.codigo
                          AND pv.vigente_desde <= @fechaCorte
                          AND (pv.vigente_hasta IS NULL OR pv.vigente_hasta >= @fechaCorte)
                        ORDER BY pv.vigente_desde DESC
                        LIMIT 1),
                       p.valor
                   ) AS ValorLimiteVigente
            FROM reg_regla_cumplimiento r
            JOIN reg_parametro_normativo p ON p.parametro_id = r.parametro_id
            WHERE (@grupoVigenteId IS NULL OR r.grupo_id IS NULL OR r.grupo_id = @grupoVigenteId)
              AND (@momento IS NULL OR r.momento = @momento)
            ORDER BY r.codigo ASC, r.regla_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaReglaEvaluacion>(
            new CommandDefinition(
                sql,
                new { grupoVigenteId, momento, fechaCorte },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var resultado = new List<ReglaCumplimientoConParametro>();
        foreach (var f in filas)
        {
            var tipo = ReglaCumplimiento.ParsearTipoControl(f.TipoControl);
            var mom = ReglaCumplimiento.ParsearMomento(f.Momento);
            var sev = ReglaCumplimiento.ParsearSeveridad(f.Severidad);
            if (tipo.EsFallo || mom.EsFallo || sev.EsFallo)
            {
                continue;
            }

            var regla = ReglaCumplimiento.Crear(
                f.ReglaId,
                f.ArticuloId,
                f.ParametroId,
                f.GrupoId,
                f.Codigo,
                f.Descripcion,
                tipo.Valor,
                mom.Valor,
                f.Expresion,
                sev.Valor);
            if (regla.EsExito)
            {
                resultado.Add(new ReglaCumplimientoConParametro(
                    regla.Valor,
                    f.CodigoParametro,
                    f.ValorLimiteVigente));
            }
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task InsertarEvaluacionCumplimiento(
        ITransaccionUnidadDeTrabajo tx,
        EvaluacionCumplimientoEntrada entrada,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(entrada);

        const string sql = """
            INSERT INTO reg_evaluacion_cumplimiento (
                evaluacion_id, regla_id, transaccion_id, fecha_corte, valor_medido, valor_limite, resultado
            ) VALUES (
                @EvaluacionId, @ReglaId, @TransaccionId, @FechaCorte, @ValorMedido, @ValorLimite, @Resultado
            );
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, entrada, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerResponsableCumplimientoActivo(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            SELECT u.usuario_id
            FROM aud_usuario u
            JOIN aud_usuario_rol ur ON ur.usuario_id = u.usuario_id AND ur.hasta IS NULL
            JOIN aud_rol r ON r.rol_id = ur.rol_id
            WHERE u.estado = 'ACTIVO'
            ORDER BY CASE
                WHEN r.nombre = 'REPRESENTANTE_LEGAL' THEN 0
                WHEN r.nombre = 'GERENTE' THEN 1
                WHEN r.nombre = 'ADMINISTRADOR' THEN 2
                ELSE 3
            END, u.usuario_id ASC
            LIMIT 1;
            """;
        return await ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(tx, sql, ct: ct).ConfigureAwait(false);
    }

    private sealed class FilaCuenta
    {
        public Guid CuentaAhorroId { get; init; }
        public Guid SocioId { get; init; }
        public string NumeroCuenta { get; init; } = string.Empty;
        public string TipoCuenta { get; init; } = "V";
        public string TipoDeposito { get; init; } = "DA";
        public DateOnly FechaApertura { get; init; }
        public long SaldoContable { get; init; }
        public long SaldoBloqueado { get; init; }
        public long InteresAcumulado { get; init; }
        public long SaldoPromedioMes { get; init; }
        public DateOnly? FechaUltimoMovimiento { get; init; }
        public string Estado { get; init; } = "ACTIVA";
        public DateOnly? FechaCierre { get; init; }
        public string? CausalCierre { get; init; }
    }

    private sealed class FilaGrupo
    {
        public Guid GrupoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public long ActivosDesde { get; init; }
        public long? ActivosHasta { get; init; }
        public int VocalesDirectivo { get; init; }
        public int VocalesControl { get; init; }
        public Guid RegimenPrevencion { get; init; }
    }

    private sealed class FilaReglaEvaluacion
    {
        public Guid ReglaId { get; init; }
        public Guid ArticuloId { get; init; }
        public Guid ParametroId { get; init; }
        public Guid? GrupoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public string TipoControl { get; init; } = string.Empty;
        public string Momento { get; init; } = string.Empty;
        public string Expresion { get; init; } = string.Empty;
        public string Severidad { get; init; } = string.Empty;
        public string CodigoParametro { get; init; } = string.Empty;
        public long ValorLimiteVigente { get; init; }
    }
}
