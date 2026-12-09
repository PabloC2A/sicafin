using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Inversiones;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TesoreriaEInversiones;

/// <summary>
/// Repositorio Dapper de <see cref="Inversion"/> sobre <c>tes_inversion</c>
/// (<c>SCRUM-122</c>, <c>ADR-035</c>).
/// </summary>
public sealed class InversionRepositorio : IInversionRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public InversionRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<Inversion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid inversionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT inversion_id AS InversionId,
                   entidad_sfn_id AS EntidadSfnId,
                   tipo AS Tipo,
                   monto AS Monto,
                   tasa AS Tasa,
                   apertura AS Apertura,
                   vencimiento AS Vencimiento,
                   estado AS Estado,
                   base_dias AS BaseDias,
                   periodicidad_pago_interes AS PeriodicidadPagoInteres,
                   interes_devengado AS InteresDevengado,
                   retencion_ir AS RetencionIr,
                   cuenta_contable_id AS CuentaContableId,
                   asiento_id AS AsientoId,
                   resolucion_id AS ResolucionId
            FROM tes_inversion
            WHERE inversion_id = @inversionId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaInversion>(
            new CommandDefinition(sql, new { inversionId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Inversion>> ListarPorEntidad(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid entidadSfnId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT inversion_id AS InversionId,
                   entidad_sfn_id AS EntidadSfnId,
                   tipo AS Tipo,
                   monto AS Monto,
                   tasa AS Tasa,
                   apertura AS Apertura,
                   vencimiento AS Vencimiento,
                   estado AS Estado,
                   base_dias AS BaseDias,
                   periodicidad_pago_interes AS PeriodicidadPagoInteres,
                   interes_devengado AS InteresDevengado,
                   retencion_ir AS RetencionIr,
                   cuenta_contable_id AS CuentaContableId,
                   asiento_id AS AsientoId,
                   resolucion_id AS ResolucionId
            FROM tes_inversion
            WHERE entidad_sfn_id = @entidadSfnId
            ORDER BY apertura DESC, inversion_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaInversion>(
            new CommandDefinition(sql, new { entidadSfnId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task<Dinero> ObtenerTotalInversionesVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? entidadSfnId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT COALESCE(SUM(monto), 0)
            FROM tes_inversion
            WHERE estado = 'VIGENTE'
              AND (@entidadSfnId IS NULL OR entidad_sfn_id = @entidadSfnId);
            """;

        var totalCentavos = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { entidadSfnId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return Dinero.DeCentavos(totalCentavos);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteCuentaContableMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM con_plan_cuenta
                WHERE cuenta_contable_id = @cuentaContableId
                  AND movimiento = 1
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { cuentaContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) != 0L;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteResolucionDirectivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM gob_resolucion_organo r
                JOIN gob_sesion s ON s.sesion_id = r.sesion_id
                JOIN gob_organo o ON o.organo_id = s.organo_id
                WHERE r.resolucion_id = @resolucionId
                  AND o.tipo = 'DIRECTIVO'
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { resolucionId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false) != 0L;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Inversion inversion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(inversion);

        const string sql = """
            INSERT INTO tes_inversion (
                inversion_id, entidad_sfn_id, tipo, monto, tasa, apertura, vencimiento,
                estado, base_dias, periodicidad_pago_interes, interes_devengado, retencion_ir,
                cuenta_contable_id, asiento_id, resolucion_id
            ) VALUES (
                @inversionId, @entidadSfnId, @tipo, @monto, @tasa, @apertura, @vencimiento,
                @estado, @baseDias, @periodicidadPagoInteres, @interesDevengado, @retencionIr,
                @cuentaContableId, @asientoId, @resolucionId
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    inversionId = inversion.InversionId,
                    entidadSfnId = inversion.EntidadSfnId,
                    tipo = inversion.Tipo,
                    monto = inversion.Monto.Centavos,
                    tasa = inversion.Tasa.Millonesimas,
                    apertura = inversion.Apertura,
                    vencimiento = inversion.Vencimiento,
                    estado = inversion.Estado,
                    baseDias = inversion.BaseDias,
                    periodicidadPagoInteres = inversion.PeriodicidadPagoInteres,
                    interesDevengado = inversion.InteresDevengado.Centavos,
                    retencionIr = inversion.RetencionIr.Centavos,
                    cuentaContableId = inversion.CuentaContableId,
                    asientoId = inversion.AsientoId,
                    resolucionId = inversion.ResolucionId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Inversion inversion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(inversion);

        const string sql = """
            UPDATE tes_inversion
            SET estado = @estado,
                interes_devengado = @interesDevengado,
                retencion_ir = @retencionIr,
                cuenta_contable_id = @cuentaContableId,
                asiento_id = @asientoId
            WHERE inversion_id = @inversionId;
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    inversionId = inversion.InversionId,
                    estado = inversion.Estado,
                    interesDevengado = inversion.InteresDevengado.Centavos,
                    retencionIr = inversion.RetencionIr.Centavos,
                    cuentaContableId = inversion.CuentaContableId,
                    asientoId = inversion.AsientoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static Inversion Mapear(FilaInversion fila) =>
        Inversion.Reconstruir(
            fila.InversionId,
            fila.EntidadSfnId,
            fila.Tipo,
            Dinero.DeCentavos(fila.Monto),
            Tasa.DeMillonesimas(fila.Tasa),
            fila.Apertura,
            fila.Vencimiento,
            fila.Estado,
            fila.BaseDias,
            fila.PeriodicidadPagoInteres,
            Dinero.DeCentavos(fila.InteresDevengado),
            Dinero.DeCentavos(fila.RetencionIr),
            fila.CuentaContableId,
            fila.AsientoId,
            fila.ResolucionId);

    private sealed class FilaInversion
    {
        public Guid InversionId { get; init; }
        public Guid EntidadSfnId { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public long Monto { get; init; }
        public long Tasa { get; init; }
        public DateOnly Apertura { get; init; }
        public DateOnly Vencimiento { get; init; }
        public string Estado { get; init; } = string.Empty;
        public int BaseDias { get; init; }
        public string PeriodicidadPagoInteres { get; init; } = string.Empty;
        public long InteresDevengado { get; init; }
        public long RetencionIr { get; init; }
        public Guid? CuentaContableId { get; init; }
        public Guid? AsientoId { get; init; }
        public Guid? ResolucionId { get; init; }
    }
}
