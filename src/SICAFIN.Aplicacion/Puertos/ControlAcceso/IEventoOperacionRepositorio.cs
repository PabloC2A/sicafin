using SICAFIN.Dominio.Bitacora;

namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>Filtro de consulta para el historial funcional de auditoría.</summary>
public sealed record FiltroHistorialAuditoria(
    string? Modulo = null,
    string? Operacion = null,
    Guid? UsuarioId = null,
    string? Entidad = null,
    string? RecursoId = null,
    ResultadoEventoOperacion? Resultado = null,
    DateTimeOffset? DesdeUtc = null,
    DateTimeOffset? HastaUtc = null,
    int Limite = 200);

/// <summary>Proyección enriquecida de lectura del historial funcional de auditoría.</summary>
public sealed record RegistroHistorialAuditoria(
    EventoOperacionAuditoria Evento,
    string NombreUsuario,
    string Dispositivo,
    string Ip,
    string? ReferenciaAutorizacion);

/// <summary>Persistencia y consulta del historial funcional de auditoría (<c>aud_evento_operacion</c>).</summary>
public interface IEventoOperacionRepositorio
{
    /// <summary>Inserta un evento funcional dentro de la transacción operativa activa.</summary>
    Task Insertar(ITransaccionUnidadDeTrabajo tx, EventoOperacionAuditoria evento, CancellationToken ct = default);

    /// <summary>Consulta eventos funcionales enriquecidos con usuario, estación y referencia externa.</summary>
    Task<IReadOnlyList<RegistroHistorialAuditoria>> Consultar(FiltroHistorialAuditoria filtro, CancellationToken ct = default);

    /// <summary>Cuenta inconsistencias en la cadena criptográfica de la bitácora técnica (<c>v_aud_cadena_rota</c>).</summary>
    Task<long> ContarRupturasCadenaTecnica(CancellationToken ct = default);
}
