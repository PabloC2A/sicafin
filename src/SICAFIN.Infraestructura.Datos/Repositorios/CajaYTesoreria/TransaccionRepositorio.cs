using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;


namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>
/// Persistencia con Dapper de la raíz de agregado <see cref="Transaccion"/>
/// (<c>tes_transaccion</c>, <c>tes_tipo_transaccion</c>; <c>ADR-035</c>).
/// </summary>
public sealed class TransaccionRepositorio : ITransaccionRepositorio
{
    /// <inheritdoc />
    public async Task<TipoTransaccionDatos?> ObtenerTipo(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT tipo_id AS TipoId,
                   codigo AS Codigo,
                   modulo AS Modulo,
                   naturaleza AS Naturaleza,
                   afecta_efectivo AS AfectaEfectivo,
                   permitida_norma AS PermitidaNorma,
                   requiere_doble_firma AS RequiereDobleFirma,
                   monto_doble_firma AS MontoDobleFirma
            FROM tes_tipo_transaccion
            WHERE tipo_id = @tipoId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaTipo>(
            new CommandDefinition(sql, new { tipoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        return fila is null
            ? null
            : new TipoTransaccionDatos(
                fila.TipoId,
                fila.Codigo,
                fila.Modulo,
                fila.Naturaleza,
                fila.AfectaEfectivo,
                fila.PermitidaNorma,
                fila.RequiereDobleFirma,
                fila.MontoDobleFirma);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerAprobadorDeSolicitudValida(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid actorId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT s.aprobador_id AS AprobadorId
            FROM aud_solicitud_aprobacion s
            WHERE s.solicitud_aprobacion_id = @solicitudAprobacionId
              AND s.estado = 'APROBADA'
              AND s.solicitante_id = @actorId
              AND s.aprobador_id IS NOT NULL
              AND s.aprobador_id <> @actorId
              AND NOT EXISTS (
                  SELECT 1
                  FROM tes_transaccion t
                  WHERE t.solicitud_aprobacion_id = s.solicitud_aprobacion_id
              )
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaAprobador>(
            new CommandDefinition(sql, new { solicitudAprobacionId, actorId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila?.AprobadorId;
    }

    /// <inheritdoc />
    public async Task<string> GenerarSiguienteComprobante(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var prefijo = FormattableString.Invariant($"CMP-{fecha:yyyyMMdd}-");
        const string sql = """
            SELECT comprobante
            FROM tes_transaccion
            WHERE comprobante LIKE @patron;
            """;

        var existentes = await tx.Conexion.QueryAsync<string>(
            new CommandDefinition(sql, new { patron = prefijo + "%" }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);

        long maximo = 0;
        foreach (var comprobante in existentes)
        {
            if (comprobante.Length > prefijo.Length &&
                long.TryParse(comprobante.AsSpan(prefijo.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var actual) &&
                actual > maximo)
            {
                maximo = actual;
            }
        }

        return FormattableString.Invariant($"{prefijo}{maximo + 1:D6}");
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        Transaccion transaccion,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por,
                asiento_id, hash_registro, solicitud_aprobacion_id
            ) VALUES (
                @transaccionId, @comprobante, @turnoId, @tipoId, @socioId, @proveedorId,
                @documentoSoporte, @fechaContable, @fechaHoraReal, @valor, @estado,
                NULL, NULL, @registradoPor, @aprobadoPor,
                @asientoId, @hashRegistro, @solicitudAprobacionId
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    transaccionId = transaccion.TransaccionId,
                    comprobante = transaccion.Comprobante,
                    turnoId = transaccion.TurnoId,
                    tipoId = transaccion.TipoId,
                    socioId = transaccion.SocioId,
                    proveedorId = transaccion.ProveedorId,
                    documentoSoporte = transaccion.DocumentoSoporte,
                    fechaContable = transaccion.FechaContable,
                    fechaHoraReal = transaccion.FechaHoraRealUtc,
                    valor = transaccion.Valor,
                    estado = transaccion.EstadoCodigo,
                    registradoPor = transaccion.RegistradoPor,
                    aprobadoPor = transaccion.AprobadoPor,
                    asientoId = transaccion.AsientoId
                        ?? throw new InvalidOperationException("La transacción debe estar contabilizada antes de persistirse."),
                    hashRegistro = transaccion.HashRegistro,
                    solicitudAprobacionId = transaccion.SolicitudAprobacionId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaAprobador
    {
        public Guid AprobadorId { get; init; }
    }

    private sealed class FilaTipo
    {
        public Guid TipoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Modulo { get; init; } = string.Empty;
        public string Naturaleza { get; init; } = string.Empty;
        public bool AfectaEfectivo { get; init; }
        public bool PermitidaNorma { get; init; }
        public bool RequiereDobleFirma { get; init; }
        public Dinero MontoDobleFirma { get; init; }
    }
}
