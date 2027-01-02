using System.Globalization;
using System.Text;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;

/// <summary>Repositorio Dapper/SQLite para el historial funcional de auditoría (<c>aud_evento_operacion</c>).</summary>
public sealed class EventoOperacionRepositorio : IEventoOperacionRepositorio
{
    private readonly ConsultaSql _consulta;

    /// <summary>Crea el repositorio.</summary>
    public EventoOperacionRepositorio(ConsultaSql consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        _consulta = consulta;
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        EventoOperacionAuditoria evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(evento);

        const string sql = """
            INSERT INTO aud_evento_operacion (
                evento_operacion_id, sesion_usuario_id, usuario_id, comando_id, fecha_hora_utc,
                modulo, operacion, entidad, recurso_id, resultado, motivo,
                autorizacion_id, asiento_id, comprobante_codigo, detalle_resumen
            ) VALUES (
                @EventoOperacionId, @SesionUsuarioId, @UsuarioId, @ComandoId, @FechaHoraUtc,
                @Modulo, @Operacion, @Entidad, @RecursoId, @Resultado, @Motivo,
                @AutorizacionId, @AsientoId, @ComprobanteCodigo, @DetalleResumen
            );
            """;

        var comando = new CommandDefinition(
            sql,
            new
            {
                EventoOperacionId = evento.EventoOperacionId.ToString("D"),
                SesionUsuarioId = evento.SesionUsuarioId.ToString("D"),
                UsuarioId = evento.UsuarioId.ToString("D"),
                ComandoId = evento.ComandoId?.ToString("D"),
                FechaHoraUtc = evento.FechaHoraUtc.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                evento.Modulo,
                evento.Operacion,
                evento.Entidad,
                evento.RecursoId,
                Resultado = FormatearResultado(evento.Resultado),
                evento.Motivo,
                AutorizacionId = evento.AutorizacionId?.ToString("D"),
                AsientoId = evento.AsientoId?.ToString("D"),
                evento.ComprobanteCodigo,
                evento.DetalleResumen,
            },
            tx.Transaccion,
            cancellationToken: ct);

        await tx.Conexion.ExecuteAsync(comando).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RegistroHistorialAuditoria>> Consultar(
        FiltroHistorialAuditoria filtro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var tope = Math.Clamp(filtro.Limite, 1, 1000);

        var sb = new StringBuilder("""
            SELECT
                e.evento_operacion_id AS EventoOperacionId,
                e.sesion_usuario_id   AS SesionUsuarioId,
                e.usuario_id          AS UsuarioId,
                e.comando_id          AS ComandoId,
                e.fecha_hora_utc      AS FechaHoraUtc,
                e.modulo              AS Modulo,
                e.operacion           AS Operacion,
                e.entidad             AS Entidad,
                e.recurso_id          AS RecursoId,
                e.resultado           AS Resultado,
                e.motivo              AS Motivo,
                e.autorizacion_id     AS AutorizacionId,
                e.asiento_id          AS AsientoId,
                e.comprobante_codigo  AS ComprobanteCodigo,
                e.detalle_resumen     AS DetalleResumen,
                u.nombre_usuario      AS NombreUsuario,
                s.dispositivo         AS Dispositivo,
                s.ip                  AS Ip,
                a.referencia          AS ReferenciaAutorizacion
            FROM aud_evento_operacion e
            INNER JOIN aud_usuario u ON u.usuario_id = e.usuario_id
            INNER JOIN aud_sesion_usuario s ON s.sesion_usuario_id = e.sesion_usuario_id
            LEFT JOIN aut_referencia_autorizacion a ON a.autorizacion_id = e.autorizacion_id
            WHERE 1 = 1
            """);

        var parametros = new DynamicParameters();
        if (!string.IsNullOrWhiteSpace(filtro.Modulo))
        {
            sb.Append(" AND e.modulo = @Modulo");
            parametros.Add("Modulo", filtro.Modulo.Trim());
        }

        if (!string.IsNullOrWhiteSpace(filtro.Operacion))
        {
            sb.Append(" AND e.operacion = @Operacion");
            parametros.Add("Operacion", filtro.Operacion.Trim());
        }

        if (filtro.UsuarioId is { } uid && uid != Guid.Empty)
        {
            sb.Append(" AND e.usuario_id = @UsuarioId");
            parametros.Add("UsuarioId", uid.ToString("D"));
        }

        if (!string.IsNullOrWhiteSpace(filtro.Entidad))
        {
            sb.Append(" AND e.entidad = @Entidad");
            parametros.Add("Entidad", filtro.Entidad.Trim());
        }

        if (!string.IsNullOrWhiteSpace(filtro.RecursoId))
        {
            sb.Append(" AND e.recurso_id = @RecursoId");
            parametros.Add("RecursoId", filtro.RecursoId.Trim());
        }

        if (filtro.Resultado is { } res)
        {
            sb.Append(" AND e.resultado = @Resultado");
            parametros.Add("Resultado", FormatearResultado(res));
        }

        if (filtro.DesdeUtc is { } desde)
        {
            sb.Append(" AND e.fecha_hora_utc >= @DesdeUtc");
            parametros.Add("DesdeUtc", desde.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        }

        if (filtro.HastaUtc is { } hasta)
        {
            sb.Append(" AND e.fecha_hora_utc <= @HastaUtc");
            parametros.Add("HastaUtc", hasta.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        }

        sb.Append(" ORDER BY e.fecha_hora_utc DESC LIMIT @Tope;");
        parametros.Add("Tope", tope);

        var filas = await _consulta.Consultar<FilaEvento>(sb.ToString(), parametros, ct).ConfigureAwait(false);
        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public Task<long> ContarRupturasCadenaTecnica(CancellationToken ct = default) =>
        _consulta.ConsultarEscalar<long>("SELECT count(*) FROM v_aud_cadena_rota;", ct: ct);

    private static RegistroHistorialAuditoria Mapear(FilaEvento f) =>
        new(
            EventoOperacionAuditoria.Reconstruir(
                Guid.Parse(f.EventoOperacionId),
                Guid.Parse(f.SesionUsuarioId),
                Guid.Parse(f.UsuarioId),
                string.IsNullOrWhiteSpace(f.ComandoId) ? null : Guid.Parse(f.ComandoId),
                DateTimeOffset.Parse(f.FechaHoraUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                f.Modulo,
                f.Operacion,
                f.Entidad,
                f.RecursoId,
                ParsearResultado(f.Resultado),
                f.Motivo,
                string.IsNullOrWhiteSpace(f.AutorizacionId) ? null : Guid.Parse(f.AutorizacionId),
                string.IsNullOrWhiteSpace(f.AsientoId) ? null : Guid.Parse(f.AsientoId),
                f.ComprobanteCodigo,
                f.DetalleResumen),
            f.NombreUsuario,
            f.Dispositivo,
            f.Ip,
            f.ReferenciaAutorizacion);

    private static string FormatearResultado(ResultadoEventoOperacion resultado) => resultado switch
    {
        ResultadoEventoOperacion.Exito => "EXITO",
        ResultadoEventoOperacion.Rechazado => "RECHAZADO",
        ResultadoEventoOperacion.Revertido => "REVERTIDO",
        _ => throw new ArgumentOutOfRangeException(nameof(resultado), resultado, null),
    };

    private static ResultadoEventoOperacion ParsearResultado(string valor) => valor switch
    {
        "EXITO" => ResultadoEventoOperacion.Exito,
        "RECHAZADO" => ResultadoEventoOperacion.Rechazado,
        "REVERTIDO" => ResultadoEventoOperacion.Revertido,
        _ => throw new InvalidOperationException($"Resultado de auditoría desconocido: {valor}."),
    };

    private sealed class FilaEvento
    {
        public string EventoOperacionId { get; set; } = string.Empty;
        public string SesionUsuarioId { get; set; } = string.Empty;
        public string UsuarioId { get; set; } = string.Empty;
        public string? ComandoId { get; set; }
        public string FechaHoraUtc { get; set; } = string.Empty;
        public string Modulo { get; set; } = string.Empty;
        public string Operacion { get; set; } = string.Empty;
        public string Entidad { get; set; } = string.Empty;
        public string RecursoId { get; set; } = string.Empty;
        public string Resultado { get; set; } = string.Empty;
        public string? Motivo { get; set; }
        public string? AutorizacionId { get; set; }
        public string? AsientoId { get; set; }
        public string? ComprobanteCodigo { get; set; }
        public string? DetalleResumen { get; set; }
        public string NombreUsuario { get; set; } = string.Empty;
        public string Dispositivo { get; set; } = string.Empty;
        public string Ip { get; set; } = string.Empty;
        public string? ReferenciaAutorizacion { get; set; }
    }
}
