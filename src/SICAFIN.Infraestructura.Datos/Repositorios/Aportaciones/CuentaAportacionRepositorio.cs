using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Aportaciones;
using SICAFIN.Dominio.Aportaciones;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Aportaciones;

/// <summary>Repositorio Dapper para productos, cuentas, movimientos y certificados de aportación patrimonial.</summary>
public sealed class CuentaAportacionRepositorio : ICuentaAportacionRepositorio
{
    public async Task<CondicionesAportacion?> ObtenerCondicionesActivas(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoAportacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT version_producto_id AS VersionProductoId,
                   producto_aportacion_id AS ProductoAportacionId,
                   numero_version AS NumeroVersion,
                   codigo AS Codigo,
                   activo AS Activo,
                   valor_nominal AS ValorNominal,
                   aporte_periodico AS AportePeriodico,
                   periodicidad AS Periodicidad,
                   permite_transferencia AS PermiteTransferencia,
                   permite_aplicacion_credito AS PermiteAplicacionCredito,
                   resolucion_id AS ResolucionId
            FROM apo_version_producto
            WHERE producto_aportacion_id = @productoAportacionId AND activo = 1
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCondiciones>(
            new CommandDefinition(sql, new { productoAportacionId = productoAportacionId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null ? null : MapearCondiciones(fila);
    }

    public async Task<CondicionesAportacion?> ObtenerCondicionesPorVersion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid versionProductoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT version_producto_id AS VersionProductoId,
                   producto_aportacion_id AS ProductoAportacionId,
                   numero_version AS NumeroVersion,
                   codigo AS Codigo,
                   activo AS Activo,
                   valor_nominal AS ValorNominal,
                   aporte_periodico AS AportePeriodico,
                   periodicidad AS Periodicidad,
                   permite_transferencia AS PermiteTransferencia,
                   permite_aplicacion_credito AS PermiteAplicacionCredito,
                   resolucion_id AS ResolucionId
            FROM apo_version_producto
            WHERE version_producto_id = @versionProductoId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCondiciones>(
            new CommandDefinition(sql, new { versionProductoId = versionProductoId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null ? null : MapearCondiciones(fila);
    }

    public async Task<CuentaAportaciones?> ObtenerPorSocioId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT c.cuenta_aportacion_id AS CuentaAportacionId,
                   c.socio_id AS SocioId,
                   c.version_producto_id AS VersionProductoId,
                   c.numero_cuenta AS NumeroCuenta,
                   c.fecha_apertura AS FechaApertura,
                   c.capital_aportado AS CapitalAportado,
                   c.certificados_emitidos AS CertificadosEmitidos,
                   c.remanente_pendiente AS RemanentePendiente,
                   c.estado AS Estado,
                   c.fecha_cierre AS FechaCierre,
                   COALESCE((SELECT MAX(m.secuencia_movimiento) FROM apo_movimiento_aportacion m WHERE m.cuenta_aportacion_id = c.cuenta_aportacion_id), 0) AS UltimaSecuencia
            FROM apo_cuenta_aportacion c
            WHERE c.socio_id = @socioId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCuenta>(
            new CommandDefinition(sql, new { socioId = socioId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        if (fila is null)
        {
            return null;
        }

        return CuentaAportaciones.Rehidratar(
            Guid.Parse(fila.CuentaAportacionId),
            Guid.Parse(fila.SocioId),
            Guid.Parse(fila.VersionProductoId),
            fila.NumeroCuenta,
            DateOnly.ParseExact(fila.FechaApertura, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            Dinero.DeCentavos(fila.CapitalAportado),
            (int)fila.CertificadosEmitidos,
            Dinero.DeCentavos(fila.RemanentePendiente),
            fila.Estado,
            string.IsNullOrWhiteSpace(fila.FechaCierre) ? null : DateOnly.ParseExact(fila.FechaCierre, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            (int)fila.UltimaSecuencia);
    }

    public async Task<long> CalcularSiguienteCorrelativoCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        var actual = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT COALESCE(MAX(rowid), 0) + 1 FROM apo_cuenta_aportacion;", transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return actual;
    }

    public async Task<long> CalcularSiguienteCorrelativoCertificado(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        var actual = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT COALESCE(MAX(rowid), 0) + 1 FROM apo_certificado_aportacion;", transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return actual;
    }

    public Task InsertarCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAportaciones cuenta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);
        const string sql = """
            INSERT INTO apo_cuenta_aportacion (
                cuenta_aportacion_id, socio_id, version_producto_id, numero_cuenta, fecha_apertura,
                capital_aportado, certificados_emitidos, remanente_pendiente, estado, fecha_cierre
            ) VALUES (
                @cuentaId, @socioId, @versionId, @numero, @fecha,
                @capital, @certificados, @remanente, @estado, @fechaCierre
            );
            """;

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                cuentaId = cuenta.CuentaAportacionId.ToString("D"),
                socioId = cuenta.SocioId.ToString("D"),
                versionId = cuenta.VersionProductoId.ToString("D"),
                numero = cuenta.NumeroCuenta,
                fecha = cuenta.FechaApertura.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                capital = cuenta.CapitalAportado.Centavos,
                certificados = cuenta.CertificadosEmitidos,
                remanente = cuenta.RemanentePendiente.Centavos,
                estado = cuenta.EstadoComoTexto(),
                fechaCierre = cuenta.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    public async Task RegistrarMovimientoYCertificados(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAportaciones cuenta,
        MovimientoAportacion movimiento,
        IReadOnlyList<CertificadoAportacion> certificados,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cuenta);
        ArgumentNullException.ThrowIfNull(movimiento);
        ArgumentNullException.ThrowIfNull(certificados);

        const string sqlMov = """
            INSERT INTO apo_movimiento_aportacion (
                movimiento_id, transaccion_id, cuenta_aportacion_id, version_producto_id,
                naturaleza, valor, saldo_resultante, certificados_emitidos, fecha_valor,
                secuencia_movimiento, revierte_movimiento_id
            ) VALUES (
                @movId, @txId, @cuentaId, @versionId,
                @naturaleza, @valor, @saldoResultante, @certificados, @fechaValor,
                @secuencia, @revierteId
            );
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlMov,
            new
            {
                movId = movimiento.MovimientoId.ToString("D"),
                txId = movimiento.TransaccionId.ToString("D"),
                cuentaId = movimiento.CuentaAportacionId.ToString("D"),
                versionId = movimiento.VersionProductoId.ToString("D"),
                naturaleza = movimiento.Naturaleza,
                valor = movimiento.Valor.Centavos,
                saldoResultante = movimiento.SaldoResultante.Centavos,
                certificados = movimiento.CertificadosEmitidos,
                fechaValor = movimiento.FechaValor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                secuencia = movimiento.SecuenciaMovimiento,
                revierteId = movimiento.RevierteMovimientoId?.ToString("D"),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        const string sqlCert = """
            INSERT INTO apo_certificado_aportacion (
                certificado_id, cuenta_aportacion_id, socio_titular_id, movimiento_origen_id,
                numero_certificado, valor_nominal, fecha_emision, estado, fecha_estado, transferido_a_certificado_id
            ) VALUES (
                @certId, @cuentaId, @socioId, @movId,
                @numero, @valorNominal, @fechaEmision, @estado, @fechaEstado, @transferidoA
            );
            """;

        foreach (var cert in certificados)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                sqlCert,
                new
                {
                    certId = cert.CertificadoId.ToString("D"),
                    cuentaId = cert.CuentaAportacionId.ToString("D"),
                    socioId = cert.SocioTitularId.ToString("D"),
                    movId = cert.MovimientoOrigenId.ToString("D"),
                    numero = cert.NumeroCertificado,
                    valorNominal = cert.ValorNominal.Centavos,
                    fechaEmision = cert.FechaEmision.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estado = cert.EstadoComoTexto(),
                    fechaEstado = cert.FechaEstado?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    transferidoA = cert.TransferidoACertificadoId?.ToString("D"),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        const string sqlUpd = """
            UPDATE apo_cuenta_aportacion
            SET capital_aportado = @capital,
                certificados_emitidos = @certificados,
                remanente_pendiente = @remanente,
                estado = @estado,
                fecha_cierre = @fechaCierre
            WHERE cuenta_aportacion_id = @cuentaId;
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlUpd,
            new
            {
                cuentaId = cuenta.CuentaAportacionId.ToString("D"),
                capital = cuenta.CapitalAportado.Centavos,
                certificados = cuenta.CertificadosEmitidos,
                remanente = cuenta.RemanentePendiente.Centavos,
                estado = cuenta.EstadoComoTexto(),
                fechaCierre = cuenta.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static CondicionesAportacion MapearCondiciones(FilaCondiciones f)
    {
        var res = CondicionesAportacion.Crear(
            Guid.Parse(f.VersionProductoId),
            Guid.Parse(f.ProductoAportacionId),
            (int)f.NumeroVersion,
            f.Codigo,
            f.Activo != 0,
            Dinero.DeCentavos(f.ValorNominal),
            f.AportePeriodico.HasValue ? Dinero.DeCentavos(f.AportePeriodico.Value) : null,
            f.Periodicidad,
            f.PermiteTransferencia != 0,
            f.PermiteAplicacionCredito != 0,
            string.IsNullOrWhiteSpace(f.ResolucionId) ? null : Guid.Parse(f.ResolucionId));
        return res.EsExito ? res.Valor : throw new InvalidOperationException(res.Error.Mensaje);
    }

    private sealed class FilaCondiciones
    {
        public string VersionProductoId { get; init; } = string.Empty;
        public string ProductoAportacionId { get; init; } = string.Empty;
        public long NumeroVersion { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public long Activo { get; init; }
        public long ValorNominal { get; init; }
        public long? AportePeriodico { get; init; }
        public string? Periodicidad { get; init; }
        public long PermiteTransferencia { get; init; }
        public long PermiteAplicacionCredito { get; init; }
        public string? ResolucionId { get; init; }
    }

    private sealed class FilaCuenta
    {
        public string CuentaAportacionId { get; init; } = string.Empty;
        public string SocioId { get; init; } = string.Empty;
        public string VersionProductoId { get; init; } = string.Empty;
        public string NumeroCuenta { get; init; } = string.Empty;
        public string FechaApertura { get; init; } = string.Empty;
        public long CapitalAportado { get; init; }
        public long CertificadosEmitidos { get; init; }
        public long RemanentePendiente { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? FechaCierre { get; init; }
        public long UltimaSecuencia { get; init; }
    }
}
