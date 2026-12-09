using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Procesos;

/// <summary>
/// Persiste y consulta <c>aud_ejecucion_proceso</c> y transiciones de <c>reg_fecha_operativa</c>
/// con Dapper (<c>SCRUM-86</c>, <c>SD-D15.C</c>, <c>ES-28</c>).
/// </summary>
public sealed class RegistroEjecuciones : IRegistroEjecuciones
{
    public RegistroEjecuciones() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<EjecucionProcesoReclamada> ReclamarEjecucionUnica(
        ITransaccionUnidadDeTrabajo tx,
        string procesoCodigo,
        DateOnly fechaNegocio,
        Guid usuarioSistemaId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(procesoCodigo);

        const string sqlBuscar = """
            SELECT ejecucion_id AS EjecucionId,
                   proceso_codigo AS ProcesoCodigo,
                   fecha_negocio AS FechaNegocio,
                   usuario_sistema_id AS UsuarioSistemaId,
                   estado AS Estado,
                   reintentos AS Reintentos,
                   punto_reanudacion AS PuntoReanudacion,
                   registros_procesados AS RegistrosProcesados,
                   registros_fallidos AS RegistrosFallidos,
                   respaldo_verificado AS RespaldoVerificado
            FROM aud_ejecucion_proceso
            WHERE proceso_codigo = @procesoCodigo
              AND fecha_negocio = @fechaNegocio
            LIMIT 1;
            """;

        var existente = await tx.Conexion.QuerySingleOrDefaultAsync<FilaEjecucion>(
            new CommandDefinition(
                sqlBuscar,
                new { procesoCodigo = procesoCodigo.Trim(), fechaNegocio },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (existente is not null)
        {
            if (existente.Estado is "COMPLETADO" or "EN_PROGRESO")
            {
                return new EjecucionProcesoReclamada(
                    existente.EjecucionId,
                    existente.ProcesoCodigo,
                    existente.FechaNegocio,
                    existente.UsuarioSistemaId,
                    existente.Estado,
                    existente.Reintentos,
                    existente.PuntoReanudacion,
                    existente.RegistrosProcesados,
                    existente.RegistrosFallidos,
                    existente.RespaldoVerificado != 0,
                    YaCompletada: existente.Estado == "COMPLETADO",
                    EnCursoPorOtraEjecucion: existente.Estado == "EN_PROGRESO");
            }

            var nuevosReintentos = existente.Reintentos + 1;
            const string sqlReanudar = """
                UPDATE aud_ejecucion_proceso
                SET estado = 'EN_PROGRESO',
                    reintentos = @reintentos,
                    finalizado_en = NULL
                WHERE ejecucion_id = @ejecucionId;
                """;
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlReanudar,
                    new { reintentos = nuevosReintentos, ejecucionId = existente.EjecucionId },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);

            return new EjecucionProcesoReclamada(
                existente.EjecucionId,
                existente.ProcesoCodigo,
                existente.FechaNegocio,
                existente.UsuarioSistemaId,
                "EN_PROGRESO",
                nuevosReintentos,
                existente.PuntoReanudacion,
                existente.RegistrosProcesados,
                existente.RegistrosFallidos,
                existente.RespaldoVerificado != 0,
                YaCompletada: false);
        }

        var nuevaId = Guid.CreateVersion7();
        var ahoraTexto = FormatearUtc(ahoraUtc);
        const string sqlInsertar = """
            INSERT INTO aud_ejecucion_proceso (
                ejecucion_id, proceso_codigo, fecha_negocio, usuario_sistema_id,
                estado, reintentos, registros_procesados, registros_fallidos, respaldo_verificado, iniciado_en
            ) VALUES (
                @ejecucionId, @procesoCodigo, @fechaNegocio, @usuarioSistemaId,
                'EN_PROGRESO', 0, 0, 0, 0, @iniciadoEn
            );
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlInsertar,
                new
                {
                    ejecucionId = nuevaId,
                    procesoCodigo = procesoCodigo.Trim(),
                    fechaNegocio,
                    usuarioSistemaId,
                    iniciadoEn = ahoraTexto,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return new EjecucionProcesoReclamada(
            nuevaId,
            procesoCodigo.Trim(),
            fechaNegocio,
            usuarioSistemaId,
            "EN_PROGRESO",
            0,
            null,
            0,
            0,
            false,
            YaCompletada: false);
    }

    /// <inheritdoc />
    public Task MarcarRespaldoVerificado(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejecucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = "UPDATE aud_ejecucion_proceso SET respaldo_verificado = 1 WHERE ejecucion_id = @ejecucionId;";
        return tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { ejecucionId }, tx.Transaccion, cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarProgreso(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejecucionId,
        string? puntoReanudacion,
        int registrosProcesados,
        int registrosFallidos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            UPDATE aud_ejecucion_proceso
            SET punto_reanudacion = @puntoReanudacion,
                registros_procesados = @registrosProcesados,
                registros_fallidos = @registrosFallidos
            WHERE ejecucion_id = @ejecucionId;
            """;
        return tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { ejecucionId, puntoReanudacion, registrosProcesados, registrosFallidos },
                tx.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task FinalizarEjecucion(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejecucionId,
        string estadoFinal,
        int registrosProcesados,
        int registrosFallidos,
        string? resumen,
        DateTimeOffset finalizadoUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            UPDATE aud_ejecucion_proceso
            SET estado = @estadoFinal,
                registros_procesados = @registrosProcesados,
                registros_fallidos = @registrosFallidos,
                resumen = @resumen,
                finalizado_en = @finalizadoEn
            WHERE ejecucion_id = @ejecucionId;
            """;
        return tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    ejecucionId,
                    estadoFinal,
                    registrosProcesados,
                    registrosFallidos,
                    resumen = resumen is not null && resumen.Length > 2000 ? resumen[..2000] : resumen,
                    finalizadoEn = FormatearUtc(finalizadoUtc),
                },
                tx.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<bool> MarcarFechaOperativaEnCierre(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaNegocio,
        Guid ejecucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        const string sql = """
            UPDATE reg_fecha_operativa
            SET estado = 'EN_CIERRE',
                ejecucion_cierre_id = @ejecucionId
            WHERE fecha_negocio = @fechaNegocio
              AND estado IN ('ABIERTA', 'EN_CIERRE');
            """;
        var afectadas = await tx.Conexion.ExecuteAsync(
            new CommandDefinition(sql, new { fechaNegocio, ejecucionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return afectadas > 0;
    }

    /// <inheritdoc />
    public async Task CerrarYAbrirSiguienteFechaOperativa(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaActual,
        DateOnly fechaSiguiente,
        Guid usuarioSistemaId,
        Guid ejecucionId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        var ahoraTexto = FormatearUtc(ahoraUtc);
        const string sqlCerrar = """
            UPDATE reg_fecha_operativa
            SET estado = 'CERRADA',
                cerrada_en = @ahora,
                ejecucion_cierre_id = @ejecucionId
            WHERE fecha_negocio = @fechaActual
              AND estado IN ('ABIERTA', 'EN_CIERRE');
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlCerrar,
                new { ahora = ahoraTexto, ejecucionId, fechaActual },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        const string sqlAbrir = """
            INSERT OR IGNORE INTO reg_fecha_operativa (
                fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por
            ) VALUES (
                @id, @fechaSiguiente, 'ABIERTA', @ahora, @usuarioSistemaId
            );
            """;
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlAbrir,
                new
                {
                    id = Guid.CreateVersion7(),
                    fechaSiguiente,
                    ahora = ahoraTexto,
                    usuarioSistemaId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static string FormatearUtc(DateTimeOffset utc) =>
        utc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private sealed class FilaEjecucion
    {
        public Guid EjecucionId { get; init; }
        public string ProcesoCodigo { get; init; } = string.Empty;
        public DateOnly FechaNegocio { get; init; }
        public Guid UsuarioSistemaId { get; init; }
        public string Estado { get; init; } = string.Empty;
        public int Reintentos { get; init; }
        public string? PuntoReanudacion { get; init; }
        public int RegistrosProcesados { get; init; }
        public int RegistrosFallidos { get; init; }
        public int RespaldoVerificado { get; init; }
    }
}
