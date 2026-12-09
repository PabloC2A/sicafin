using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.D2;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>SQL de resolución y consulta. El motivo se conserva en el resultado inmutable del comando, sin alterar v4.</summary>
public sealed class SolicitudAprobacionRepositorio : ISolicitudAprobacionRepositorio
{
    /// <summary>Registra los manejadores compartidos de Guid y fechas.</summary>
    public SolicitudAprobacionRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<SolicitudAprobacionDto?> Obtener(ITransaccionUnidadDeTrabajo tx, Guid solicitudId, CancellationToken ct)
    {
        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaSolicitud>(new CommandDefinition(
            """
            SELECT s.solicitud_aprobacion_id AS SolicitudId, s.operacion AS Operacion,
                   s.solicitante_id AS SolicitanteId, u.nombre_usuario AS Solicitante,
                   s.aprobador_id AS AprobadorId, s.estado AS Estado,
                   s.fecha_solicitud AS FechaSolicitud, s.fecha_resolucion AS FechaResolucion,
                   s.intencion_financiera_id AS IntencionFinancieraId, COALESCE(i.monto_centavos, 0) AS MontoCentavos,
                   (SELECT CASE WHEN json_valid(c.resultado_json) THEN json_extract(c.resultado_json, '$.motivoRechazo') END
                    FROM aud_comando_procesado c
                    JOIN aud_sesion_usuario su ON su.sesion_usuario_id = c.sesion_usuario_id
                    WHERE c.entidad_tabla = 'aud_solicitud_aprobacion' AND c.registro_id = s.solicitud_aprobacion_id
                      AND c.operacion = @operacion AND su.usuario_id = s.aprobador_id) AS MotivoRechazo
            FROM aud_solicitud_aprobacion s
            JOIN aud_usuario u ON u.usuario_id = s.solicitante_id
            LEFT JOIN aud_intencion_financiera i ON i.intencion_financiera_id = s.intencion_financiera_id
            WHERE s.solicitud_aprobacion_id = @solicitudId;
            """, new { solicitudId, operacion = ServicioAprobarOperacionConDobleFirma.OperacionResolver }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : new SolicitudAprobacionDto(
            Guid.Parse(fila.SolicitudId), fila.Operacion, Guid.Parse(fila.SolicitanteId), fila.Solicitante,
            fila.AprobadorId is null ? null : Guid.Parse(fila.AprobadorId), fila.Estado,
            DateTimeOffset.Parse(fila.FechaSolicitud, CultureInfo.InvariantCulture),
            fila.FechaResolucion is null ? null : DateTimeOffset.Parse(fila.FechaResolucion, CultureInfo.InvariantCulture),
            fila.IntencionFinancieraId is null ? null : Guid.Parse(fila.IntencionFinancieraId), fila.MontoCentavos, fila.MotivoRechazo);
    }

    private sealed class FilaSolicitud
    {
        public string SolicitudId { get; set; } = string.Empty;
        public string Operacion { get; set; } = string.Empty;
        public string SolicitanteId { get; set; } = string.Empty;
        public string Solicitante { get; set; } = string.Empty;
        public string? AprobadorId { get; set; }
        public string Estado { get; set; } = string.Empty;
        public string FechaSolicitud { get; set; } = string.Empty;
        public string? FechaResolucion { get; set; }
        public string? IntencionFinancieraId { get; set; }
        public long MontoCentavos { get; set; }
        public string? MotivoRechazo { get; set; }
    }

    /// <inheritdoc />
    public async Task<bool> Resolver(ITransaccionUnidadDeTrabajo tx, SolicitudAprobacion solicitud, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var filas = await tx.Conexion.ExecuteAsync(new CommandDefinition(
            """
            UPDATE aud_solicitud_aprobacion
            SET estado = @Estado, aprobador_id = @AprobadorId, fecha_resolucion = @fecha
            WHERE solicitud_aprobacion_id = @SolicitudId AND estado = 'PENDIENTE';
            """, new
            {
                solicitud.Estado,
                solicitud.AprobadorId,
                solicitud.SolicitudId,
                fecha = solicitud.FechaResolucion!.Value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
            }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return filas == 1;
    }
}
