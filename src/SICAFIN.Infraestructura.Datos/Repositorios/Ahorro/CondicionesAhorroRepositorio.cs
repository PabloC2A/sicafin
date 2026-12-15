using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;


namespace SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="CondicionesAhorro"/> (<c>aho_version_producto</c>)
/// y <see cref="TasaAhorro"/> (<c>aho_tasa_ahorro</c>).
/// </summary>
public sealed class CondicionesAhorroRepositorio : ICondicionesAhorroRepositorio
{
    public async Task<CondicionesAhorro?> ObtenerPorProductoId(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct)
    {
        const string sqlVersion = """
            SELECT version_producto_id AS VersionProductoId,
                   producto_id AS ProductoId,
                   codigo AS Codigo,
                   activo AS Activo,
                   retirable AS Retirable,
                   saldo_minimo AS SaldoMinimoCentavos,
                   aporte_periodico AS AportePeriodicoCentavos,
                   periodicidad AS Periodicidad,
                   resolucion_id AS ResolucionId
            FROM aho_version_producto
            WHERE producto_id = @productoId
            ORDER BY numero_version DESC LIMIT 1;
            """;

        var filaComp = await tx.Conexion.QuerySingleOrDefaultAsync<FilaVersion>(new CommandDefinition(
            sqlVersion,
            new { productoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (filaComp is null)
        {
            return null;
        }

        const string sqlTasas = """
            SELECT tasa_id AS TasaId,
                   version_producto_id AS VersionProductoId,
                   tasa_nominal_anual AS TasaNominalAnualMillonesimas,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   resolucion_id AS ResolucionId
            FROM aho_tasa_ahorro
            WHERE version_producto_id = @versionProductoId
            ORDER BY vigente_desde ASC;
            """;

        var filasTasa = await tx.Conexion.QueryAsync<FilaTasa>(new CommandDefinition(
            sqlTasas,
            new { versionProductoId = filaComp.VersionProductoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var tasas = filasTasa.Select(f => TasaAhorro.Rehidratar(
            f.TasaId,
            f.VersionProductoId,
            f.TasaNominalAnualMillonesimas,
            f.VigenteDesde,
            f.VigenteHasta,
            f.ResolucionId));

        return CondicionesAhorro.Rehidratar(
            filaComp.VersionProductoId,
            filaComp.ProductoId,
            filaComp.Codigo,
            filaComp.Activo != 0,
            filaComp.Retirable != 0,
            filaComp.SaldoMinimoCentavos,
            filaComp.AportePeriodicoCentavos,
            filaComp.Periodicidad,
            filaComp.ResolucionId,
            tasas);
    }

    public Task Insertar(ITransaccionUnidadDeTrabajo tx, CondicionesAhorro condiciones, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO aho_version_producto (
                version_producto_id, producto_id, codigo, activo, retirable,
                aporte_periodico, periodicidad, resolucion_id, saldo_minimo, numero_version
            ) VALUES (
                @VersionProductoId, @ProductoId, @Codigo, @Activo, @Retirable,
                @AportePeriodicoCentavos, @Periodicidad, @ResolucionId, @SaldoMinimoCentavos,
                (SELECT COALESCE(MAX(numero_version), 0) + 1 FROM aho_version_producto WHERE producto_id = @ProductoId)
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                condiciones.VersionProductoId,
                condiciones.ProductoId,
                condiciones.Codigo,
                Activo = condiciones.Activo ? 1 : 0,
                Retirable = condiciones.Retirable ? 1 : 0,
                AportePeriodicoCentavos = condiciones.AportePeriodico?.Centavos,
                condiciones.Periodicidad,
                condiciones.ResolucionId,
                SaldoMinimoCentavos = condiciones.SaldoMinimo.Centavos,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    public Task ActualizarActivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid versionProductoId,
        bool activo,
        Guid? resolucionId,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE aho_version_producto
            SET activo = @activo,
                resolucion_id = COALESCE(@resolucionId, resolucion_id)
            WHERE version_producto_id = @versionProductoId;
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { versionProductoId, activo = activo ? 1 : 0, resolucionId },
            tx.Transaccion,
            cancellationToken: ct));
    }

    public Task CerrarTasaVigente(
        ITransaccionUnidadDeTrabajo tx,
        Guid tasaId,
        DateOnly vigenteHasta,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE aho_tasa_ahorro
            SET vigente_hasta = @vigenteHasta
            WHERE tasa_id = @tasaId;
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { tasaId, vigenteHasta },
            tx.Transaccion,
            cancellationToken: ct));
    }

    public Task InsertarTasa(ITransaccionUnidadDeTrabajo tx, TasaAhorro tasa, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO aho_tasa_ahorro (
                tasa_id, version_producto_id, tasa_nominal_anual, vigente_desde, vigente_hasta, resolucion_id
            ) VALUES (
                @TasaId, @VersionProductoId, @TasaNominalAnualMillonesimas, @VigenteDesde, @VigenteHasta, @ResolucionId
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                tasa.TasaId,
                tasa.VersionProductoId,
                TasaNominalAnualMillonesimas = tasa.TasaNominalAnual.Millonesimas,
                tasa.VigenteDesde,
                tasa.VigenteHasta,
                tasa.ResolucionId,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    private sealed class FilaVersion
    {
        public Guid VersionProductoId { get; init; }
        public Guid ProductoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public int Activo { get; init; }
        public int Retirable { get; init; }
        public long SaldoMinimoCentavos { get; init; }
        public long? AportePeriodicoCentavos { get; init; }
        public string? Periodicidad { get; init; }
        public Guid? ResolucionId { get; init; }
    }

    private sealed class FilaTasa
    {
        public Guid TasaId { get; init; }
        public Guid VersionProductoId { get; init; }
        public long TasaNominalAnualMillonesimas { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public Guid? ResolucionId { get; init; }
    }
}
