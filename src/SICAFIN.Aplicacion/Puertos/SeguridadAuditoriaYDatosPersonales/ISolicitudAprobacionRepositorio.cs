using SICAFIN.Aplicacion.D2;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>Persistencia de solicitudes y lectura de su intención y evidencia inmutables (ADR-034/035).</summary>
public interface ISolicitudAprobacionRepositorio
{
    /// <summary>Consulta exclusivamente una solicitud y su intención registrada en el servidor.</summary>
    Task<SolicitudAprobacionDto?> Obtener(ITransaccionUnidadDeTrabajo tx, Guid solicitudId, CancellationToken ct);

    /// <summary>Resuelve solo una fila pendiente. No modifica la transacción financiera.</summary>
    Task<bool> Resolver(ITransaccionUnidadDeTrabajo tx, SolicitudAprobacion solicitud, CancellationToken ct);
}
