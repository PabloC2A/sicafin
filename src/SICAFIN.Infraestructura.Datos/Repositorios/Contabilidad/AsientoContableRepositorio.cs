using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;

/// <summary>
/// Persistencia con Dapper del agregado <see cref="AsientoContable"/> y su detalle
/// (<c>con_asiento_contable</c>, <c>con_asiento_detalle</c>).
/// </summary>
public sealed class AsientoContableRepositorio :
    IAsientoContableRepositorio,
    IAsientoManualRepositorio,
    IAsientoCorreccionRepositorio,
    IAsientoCierreRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public AsientoContableRepositorio() => ManejadoresDeTipo.Registrar();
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

    /// <inheritdoc />
    public async Task Anular(ITransaccionUnidadDeTrabajo tx, Guid asientoId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE con_asiento_contable
            SET estado = 'ANULADO'
            WHERE asiento_id = @asientoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { asientoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerReversoPorAsientoOriginalId(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoOriginalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT asiento_id
            FROM con_asiento_contable
            WHERE revierte_asiento_id = @asientoOriginalId
              AND estado <> 'ANULADO'
            LIMIT 1;
            """;

        return await tx.Conexion.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(sql, new { asientoOriginalId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> TieneTransaccionTesoreriaVinculada(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS(
                SELECT 1 FROM tes_transaccion WHERE asiento_id = @asientoId
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { asientoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false) != 0L;
    }

    /// <inheritdoc />
    public async Task<CuentaPlanPorCodigoDatos?> ObtenerCuentaPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigoCanonico,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoCanonico);

        const string sql = """
            SELECT c.cuenta_contable_id AS CuentaContableId,
                   c.codigo AS Codigo,
                   c.movimiento AS Movimiento,
                   EXISTS(SELECT 1 FROM con_plan_cuenta h WHERE h.padre_id = c.cuenta_contable_id) AS TieneSubcuentas,
                   c.vigente_desde AS VigenteDesde,
                   c.vigente_hasta AS VigenteHasta
            FROM con_plan_cuenta c
            WHERE replace(c.codigo, '.', '') = @codigoCanonico
            ORDER BY CASE WHEN c.vigente_hasta IS NULL THEN 0 ELSE 1 END,
                     c.vigente_desde DESC
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaCuentaPorCodigo>(
            new CommandDefinition(sql, new { codigoCanonico }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : new CuentaPlanPorCodigoDatos(
                fila.CuentaContableId,
                fila.Codigo,
                fila.Movimiento != 0L,
                fila.TieneSubcuentas != 0L,
                fila.VigenteDesde,
                fila.VigenteHasta);
    }

    /// <inheritdoc />
    public async Task<PeriodoContableManualDatos?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.periodo_contable_id = @periodoContableId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(sql, new { periodoContableId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : new PeriodoContableManualDatos(fila.PeriodoContableId, fila.Anio, fila.Mes, fila.Estado);
    }

    /// <inheritdoc />
    public async Task<PeriodoContableManualDatos?> ObtenerPeriodoPorFecha(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default)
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
            : new PeriodoContableManualDatos(fila.PeriodoContableId, fila.Anio, fila.Mes, fila.Estado);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CuentaImputableDatos>> ObtenerCuentasPorIds(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyCollection<Guid> cuentasIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(cuentasIds);

        if (cuentasIds.Count == 0)
        {
            return new Dictionary<Guid, CuentaImputableDatos>();
        }

        var idsTexto = cuentasIds
            .Where(static id => id != Guid.Empty)
            .Select(static id => id.ToString("D", CultureInfo.InvariantCulture))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (idsTexto.Length == 0)
        {
            return new Dictionary<Guid, CuentaImputableDatos>();
        }

        const string sql = """
            SELECT cuenta_contable_id AS CuentaContableId,
                   codigo AS Codigo,
                   nombre AS Nombre,
                   movimiento AS MovimientoEntero,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM con_plan_cuenta
            WHERE cuenta_contable_id IN @ids;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCuentaImputable>(
            new CommandDefinition(sql, new { ids = idsTexto }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return filas.ToDictionary(
            static f => f.CuentaContableId,
            static f => new CuentaImputableDatos(
                f.CuentaContableId,
                f.Codigo,
                f.Nombre,
                f.MovimientoEntero != 0,
                f.VigenteDesde,
                f.VigenteHasta));
    }

    /// <inheritdoc />
    public async Task<bool> InstitucionExigeAprobacionAsiento(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT exige_aprobacion_asiento
            FROM reg_institucion
            LIMIT 1;
            """;

        var valor = await tx.Conexion.QuerySingleOrDefaultAsync<long?>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return !valor.HasValue || valor.Value != 0;
    }

    /// <inheritdoc />
    public async Task<AsientoContable?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sqlCabecera = """
            SELECT asiento_id AS AsientoId,
                   numero AS Numero,
                   periodo_contable_id AS PeriodoContableId,
                   fecha AS Fecha,
                   tipo AS Tipo,
                   origen AS Origen,
                   glosa AS Glosa,
                   total_debe AS TotalDebe,
                   total_haber AS TotalHaber,
                   estado AS Estado,
                   revierte_asiento_id AS RevierteAsientoId,
                   motivo_reverso AS MotivoReverso,
                   elaborado_por AS ElaboradoPor,
                   aprobado_por AS AprobadoPor,
                   hash_registro AS HashRegistro
            FROM con_asiento_contable
            WHERE asiento_id = @asientoId
            LIMIT 1;
            """;

        var cabecera = await tx.Conexion.QuerySingleOrDefaultAsync<FilaAsiento>(
            new CommandDefinition(sqlCabecera, new { asientoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        if (cabecera is null)
        {
            return null;
        }

        var tipo = AsientoContable.ParsearTipo(cabecera.Tipo);
        var origen = AsientoContable.ParsearOrigen(cabecera.Origen);
        var estado = AsientoContable.ParsearEstado(cabecera.Estado);
        if (tipo.EsFallo || origen.EsFallo || estado.EsFallo)
        {
            throw new InvalidOperationException("Registro en con_asiento_contable contiene enumeraciones no válidas.");
        }

        const string sqlDetalle = """
            SELECT detalle_id AS DetalleId,
                   cuenta_contable_id AS CuentaContableId,
                   socio_id AS SocioId,
                   debe AS Debe,
                   haber AS Haber,
                   referencia AS Referencia
            FROM con_asiento_detalle
            WHERE asiento_id = @asientoId
            ORDER BY detalle_id ASC;
            """;

        var detalles = await tx.Conexion.QueryAsync<FilaLineaAsiento>(
            new CommandDefinition(sqlDetalle, new { asientoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return AsientoContable.Reconstruir(
            cabecera.AsientoId,
            cabecera.Numero,
            cabecera.PeriodoContableId,
            cabecera.Fecha,
            tipo.Valor,
            origen.Valor,
            cabecera.Glosa,
            estado.Valor,
            cabecera.ElaboradoPor,
            cabecera.AprobadoPor,
            cabecera.RevierteAsientoId,
            cabecera.MotivoReverso,
            cabecera.TotalDebe,
            cabecera.TotalHaber,
            cabecera.HashRegistro,
            detalles.Select(static d => new LineaAsiento(
                d.DetalleId,
                d.CuentaContableId,
                d.SocioId,
                d.Debe,
                d.Haber,
                d.Referencia)));
    }

    /// <inheritdoc />
    public Task RegistrarExcepcionAprobacionEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateOnly fechaAsiento,
        DateTimeOffset fechaHoraUtc,
        string justificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(justificacion);

        var fechaUtcTexto = fechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var registroId = asientoId.ToString("D", CultureInfo.InvariantCulture);
        var motivoLimpio = RecortarTexto(justificacion);
        var valorNuevoJson = JsonSerializer.Serialize(new
        {
            excepcion = "R-05_APROBACION_ASIENTO_MISMO_USUARIO",
            asiento_id = registroId,
            usuario_id = usuarioId.ToString("D", CultureInfo.InvariantCulture),
            fecha_asiento = fechaAsiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fecha_hora_utc = fechaUtcTexto,
            justificacion = motivoLimpio,
        });

        return InsertarBitacoraEncadenadaAsync(tx, registroId, fechaUtcTexto, valorNuevoJson, motivoLimpio, ct);
    }

    /// <inheritdoc />
    public Task RegistrarRechazoEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateTimeOffset fechaHoraUtc,
        string motivo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        var fechaUtcTexto = fechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var registroId = asientoId.ToString("D", CultureInfo.InvariantCulture);
        var motivoLimpio = RecortarTexto(motivo);
        var valorNuevoJson = JsonSerializer.Serialize(new
        {
            evento = "RECHAZO_APROBACION_ASIENTO",
            asiento_id = registroId,
            rechazado_por = usuarioId.ToString("D", CultureInfo.InvariantCulture),
            estado = "BORRADOR",
            fecha_hora_utc = fechaUtcTexto,
            motivo = motivoLimpio,
        });

        return InsertarBitacoraEncadenadaAsync(tx, registroId, fechaUtcTexto, valorNuevoJson, motivoLimpio, ct);
    }

    /// <inheritdoc />
    public Task RegistrarAnulacionEnBitacora(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid usuarioId,
        DateTimeOffset fechaHoraUtc,
        string motivo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        var fechaUtcTexto = fechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var registroId = asientoId.ToString("D", CultureInfo.InvariantCulture);
        var motivoLimpio = RecortarTexto(motivo);
        var valorNuevoJson = JsonSerializer.Serialize(new
        {
            evento = "ANULACION_BORRADOR_ASIENTO",
            asiento_id = registroId,
            anulado_por = usuarioId.ToString("D", CultureInfo.InvariantCulture),
            estado = "ANULADO",
            fecha_hora_utc = fechaUtcTexto,
            motivo = motivoLimpio,
        });

        return InsertarBitacoraEncadenadaAsync(tx, registroId, fechaUtcTexto, valorNuevoJson, motivoLimpio, ct);
    }

    private static async Task InsertarBitacoraEncadenadaAsync(
        ITransaccionUnidadDeTrabajo tx,
        string registroId,
        string fechaUtcTexto,
        string valorNuevoJson,
        string motivo,
        CancellationToken ct)
    {
        const string sqlUltimoHash = """
            SELECT hash_actual
            FROM aud_bitacora_auditoria
            ORDER BY evento_id DESC
            LIMIT 1;
            """;

        const string sqlPoliticaBitacora = """
            SELECT politica_retencion_id
            FROM aud_politica_retencion
            WHERE tipo_registro = 'BITACORA' AND soporte = 'DIGITAL'
            ORDER BY politica_retencion_id ASC
            LIMIT 1;
            """;

        const string sqlPoliticaAlternativa = """
            SELECT politica_retencion_id
            FROM aud_politica_retencion
            ORDER BY politica_retencion_id ASC
            LIMIT 1;
            """;

        const string sqlInsertarBitacora = """
            INSERT INTO aud_bitacora_auditoria (
                sesion_usuario_id,
                politica_retencion_id,
                fecha_hora_utc,
                tabla,
                registro_id,
                accion,
                valor_anterior,
                valor_nuevo,
                motivo,
                hash_anterior,
                hash_actual
            ) VALUES (
                ctx_sesion(),
                @politicaRetencionId,
                @fechaHoraUtc,
                'con_asiento_contable',
                @registroId,
                'UPDATE',
                NULL,
                @valorNuevo,
                @motivo,
                @hashAnterior,
                @hashActual
            );
            """;

        var hashAnterior = await tx.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            sqlUltimoHash,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var politicaRetencionId = await tx.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            sqlPoliticaBitacora,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)
            ?? await tx.Conexion.QuerySingleAsync<string>(new CommandDefinition(
                sqlPoliticaAlternativa,
                transaction: tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var cadena = string.Concat(
            hashAnterior ?? string.Empty,
            "|",
            fechaUtcTexto,
            "|con_asiento_contable|",
            registroId,
            "|UPDATE||",
            valorNuevoJson);
        var hashActual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(cadena)));

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sqlInsertarBitacora,
            new
            {
                politicaRetencionId,
                fechaHoraUtc = fechaUtcTexto,
                registroId,
                valorNuevo = valorNuevoJson,
                motivo,
                hashAnterior,
                hashActual,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static string RecortarTexto(string texto)
    {
        var limpio = texto.Trim();
        return limpio.Length > AsientoContable.LongitudMaximaTexto
            ? limpio[..AsientoContable.LongitudMaximaTexto]
            : limpio;
    }

    private sealed class FilaCuentaImputable
    {
        public Guid CuentaContableId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public long MovimientoEntero { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
    }

    private sealed class FilaAsiento
    {
        public Guid AsientoId { get; init; }
        public string Numero { get; init; } = string.Empty;
        public Guid PeriodoContableId { get; init; }
        public DateOnly Fecha { get; init; }
        public string Tipo { get; init; } = string.Empty;
        public string Origen { get; init; } = string.Empty;
        public string Glosa { get; init; } = string.Empty;
        public Dinero TotalDebe { get; init; }
        public Dinero TotalHaber { get; init; }
        public string Estado { get; init; } = string.Empty;
        public Guid? RevierteAsientoId { get; init; }
        public string? MotivoReverso { get; init; }
        public Guid ElaboradoPor { get; init; }
        public Guid? AprobadoPor { get; init; }
        public string HashRegistro { get; init; } = string.Empty;
    }

    private sealed class FilaLineaAsiento
    {
        public Guid DetalleId { get; init; }
        public Guid CuentaContableId { get; init; }
        public Guid? SocioId { get; init; }
        public Dinero Debe { get; init; }
        public Dinero Haber { get; init; }
        public string? Referencia { get; init; }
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

    private sealed class FilaCuentaPorCodigo
    {
        public Guid CuentaContableId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public long Movimiento { get; init; }
        public long TieneSubcuentas { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
    }
}
