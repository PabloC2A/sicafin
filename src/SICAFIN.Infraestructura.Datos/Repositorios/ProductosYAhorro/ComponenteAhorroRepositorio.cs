using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ComponenteAhorro"/> (<c>aho_componente_ahorro</c>)
/// y <see cref="TasaAhorro"/> (<c>aho_tasa_ahorro</c>, ADR-035).
/// </summary>
public sealed class ComponenteAhorroRepositorio : IComponenteAhorroRepositorio
{
    public async Task<ComponenteAhorro?> ObtenerPorProductoId(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct)
    {
        const string sqlComponente = """
            SELECT componente_id AS ComponenteId,
                   producto_id AS ProductoId,
                   codigo AS Codigo,
                   activo AS Activo,
                   retirable AS Retirable,
                   saldo_minimo AS SaldoMinimoCentavos,
                   aporte_periodico AS AportePeriodicoCentavos,
                   periodicidad AS Periodicidad,
                   resolucion_id AS ResolucionId
            FROM aho_componente_ahorro
            WHERE producto_id = @productoId;
            """;

        var filaComp = await tx.Conexion.QuerySingleOrDefaultAsync<FilaComponente>(new CommandDefinition(
            sqlComponente,
            new { productoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (filaComp is null)
        {
            return null;
        }

        const string sqlTasas = """
            SELECT tasa_id AS TasaId,
                   componente_id AS ComponenteId,
                   tasa_nominal_anual AS TasaNominalAnualMillonesimas,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta,
                   resolucion_id AS ResolucionId
            FROM aho_tasa_ahorro
            WHERE componente_id = @componenteId
            ORDER BY vigente_desde ASC;
            """;

        var filasTasa = await tx.Conexion.QueryAsync<FilaTasa>(new CommandDefinition(
            sqlTasas,
            new { componenteId = filaComp.ComponenteId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var tasas = filasTasa.Select(f => TasaAhorro.Rehidratar(
            f.TasaId,
            f.ComponenteId,
            f.TasaNominalAnualMillonesimas,
            f.VigenteDesde,
            f.VigenteHasta,
            f.ResolucionId));

        return ComponenteAhorro.Rehidratar(
            filaComp.ComponenteId,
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

    public Task Insertar(ITransaccionUnidadDeTrabajo tx, ComponenteAhorro componente, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO aho_componente_ahorro (
                componente_id, producto_id, codigo, activo, retirable,
                aporte_periodico, periodicidad, resolucion_id, saldo_minimo
            ) VALUES (
                @ComponenteId, @ProductoId, @Codigo, @Activo, @Retirable,
                @AportePeriodicoCentavos, @Periodicidad, @ResolucionId, @SaldoMinimoCentavos
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                componente.ComponenteId,
                componente.ProductoId,
                componente.Codigo,
                Activo = componente.Activo ? 1 : 0,
                Retirable = componente.Retirable ? 1 : 0,
                AportePeriodicoCentavos = componente.AportePeriodico?.Centavos,
                componente.Periodicidad,
                componente.ResolucionId,
                SaldoMinimoCentavos = componente.SaldoMinimo.Centavos,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    public Task ActualizarActivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid componenteId,
        bool activo,
        Guid? resolucionId,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE aho_componente_ahorro
            SET activo = @activo,
                resolucion_id = COALESCE(@resolucionId, resolucion_id)
            WHERE componente_id = @componenteId;
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { componenteId, activo = activo ? 1 : 0, resolucionId },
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
                tasa_id, componente_id, tasa_nominal_anual, vigente_desde, vigente_hasta, resolucion_id
            ) VALUES (
                @TasaId, @ComponenteId, @TasaNominalAnualMillonesimas, @VigenteDesde, @VigenteHasta, @ResolucionId
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                tasa.TasaId,
                tasa.ComponenteId,
                TasaNominalAnualMillonesimas = tasa.TasaNominalAnual.Millonesimas,
                tasa.VigenteDesde,
                tasa.VigenteHasta,
                tasa.ResolucionId,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    private sealed class FilaComponente
    {
        public Guid ComponenteId { get; init; }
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
        public Guid ComponenteId { get; init; }
        public long TasaNominalAnualMillonesimas { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public Guid? ResolucionId { get; init; }
    }
}
