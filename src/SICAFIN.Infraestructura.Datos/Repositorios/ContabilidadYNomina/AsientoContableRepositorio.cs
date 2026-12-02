using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>
/// Persistencia con Dapper del agregado <see cref="AsientoContable"/> y su detalle
/// (<c>con_asiento_contable</c>, <c>con_asiento_detalle</c>; <c>ADR-035</c>).
/// </summary>
public sealed class AsientoContableRepositorio : IAsientoContableRepositorio
{
    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT fecha_negocio AS Fecha
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaFecha>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return fila?.Fecha;
    }

    /// <inheritdoc />
    public async Task<PeriodoContableContexto?> ObtenerPeriodoParaFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE e.anio = @anio AND p.mes = @mes
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(
                sql,
                new { anio = fecha.Year, mes = fecha.Month },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : new PeriodoContableContexto(
                fila.PeriodoContableId,
                fila.Anio,
                fila.Mes,
                string.Equals(fila.Estado, "ABIERTO", StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MatrizContable>> ListarMatrizVigente(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        DateOnly fecha,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT tipo_id AS TipoId,
                   componente AS Componente,
                   producto_id AS ProductoId,
                   segmento_id AS SegmentoId,
                   estado_cartera AS EstadoCartera,
                   cuenta_debe_id AS CuentaDebeId,
                   cuenta_haber_id AS CuentaHaberId,
                   vigente_desde AS VigenteDesde
            FROM con_matriz_contable
            WHERE tipo_id = @tipoId AND vigente_desde <= @fecha
            ORDER BY vigente_desde DESC, matriz_id ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaMatriz>(
            new CommandDefinition(sql, new { tipoId, fecha }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return
        [
            .. filas.Select(static f => new MatrizContable(
                f.TipoId,
                f.Componente,
                f.ProductoId,
                f.SegmentoId,
                f.EstadoCartera,
                f.CuentaDebeId,
                f.CuentaHaberId,
                f.VigenteDesde)),
        ];
    }

    /// <inheritdoc />
    public async Task<string> GenerarSiguienteNumeroAsiento(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var prefijo = FormattableString.Invariant($"ASI-{fecha:yyyyMM}-");
        const string sql = """
            SELECT numero
            FROM con_asiento_contable
            WHERE numero LIKE @patron;
            """;

        var existentes = await tx.Conexion.QueryAsync<string>(
            new CommandDefinition(sql, new { patron = prefijo + "%" }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        long maximo = 0;
        foreach (var numero in existentes)
        {
            if (numero.Length > prefijo.Length &&
                long.TryParse(numero.AsSpan(prefijo.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var actual) &&
                actual > maximo)
            {
                maximo = actual;
            }
        }

        return FormattableString.Invariant($"{prefijo}{maximo + 1:D6}");
    }

    /// <inheritdoc />
    public async Task InsertarBorradorYDetalles(
        ITransaccionUnidadDeTrabajo tx,
        AsientoContable asiento,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(asiento);

        const string sqlCabecera = """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso,
                elaborado_por, aprobado_por, hash_registro
            ) VALUES (
                @asientoId, @numero, @periodoContableId, @fecha, @tipo, @origen, @glosa,
                @totalDebe, @totalHaber, @estado, @revierteAsientoId, @motivoReverso,
                @elaboradoPor, NULL, @hashRegistro
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlCabecera,
                new
                {
                    asientoId = asiento.AsientoId,
                    numero = asiento.Numero,
                    periodoContableId = asiento.PeriodoContableId,
                    fecha = asiento.Fecha,
                    tipo = asiento.TipoCodigo,
                    origen = asiento.OrigenCodigo,
                    glosa = asiento.Glosa,
                    totalDebe = asiento.TotalDebe,
                    totalHaber = asiento.TotalHaber,
                    estado = "BORRADOR",
                    revierteAsientoId = asiento.RevierteAsientoId,
                    motivoReverso = asiento.MotivoReverso,
                    elaboradoPor = asiento.ElaboradoPor,
                    hashRegistro = asiento.HashRegistro,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        const string sqlDetalle = """
            INSERT INTO con_asiento_detalle (
                detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
            ) VALUES (
                @detalleId, @asientoId, @cuentaContableId, @socioId, @debe, @haber, @referencia
            );
            """;

        foreach (var linea in asiento.Lineas)
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlDetalle,
                    new
                    {
                        detalleId = linea.DetalleId,
                        asientoId = asiento.AsientoId,
                        cuentaContableId = linea.CuentaContableId,
                        socioId = linea.SocioId,
                        debe = linea.Debe,
                        haber = linea.Haber,
                        referencia = linea.Referencia,
                    },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task Aprobar(ITransaccionUnidadDeTrabajo tx, Guid asientoId, Guid aprobadoPor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE con_asiento_contable
            SET estado = 'APROBADO',
                aprobado_por = @aprobadoPor
            WHERE asiento_id = @asientoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { asientoId, aprobadoPor }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaFecha
    {
        public DateOnly Fecha { get; init; }
    }

    private sealed class FilaPeriodo
    {
        public Guid PeriodoContableId { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaMatriz
    {
        public Guid TipoId { get; init; }
        public string? Componente { get; init; }
        public Guid? ProductoId { get; init; }
        public Guid? SegmentoId { get; init; }
        public string? EstadoCartera { get; init; }
        public Guid CuentaDebeId { get; init; }
        public Guid CuentaHaberId { get; init; }
        public DateOnly VigenteDesde { get; init; }
    }
}
