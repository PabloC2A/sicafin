using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Bitacora;

/// <summary>Resultado funcional de una operación registrada en el historial de auditoría.</summary>
public enum ResultadoEventoOperacion
{
    Exito,
    Rechazado,
    Revertido,
}

/// <summary>
/// Registro inmutable de auditoría funcional (Audit Trail estilo Mifos) correlacionado con la sesión,
/// usuario, autorización externa, comprobante y asiento contable (<c>aud_evento_operacion</c>).
/// </summary>
public sealed class EventoOperacionAuditoria
{
    private EventoOperacionAuditoria(
        Guid eventoOperacionId,
        Guid sesionUsuarioId,
        Guid usuarioId,
        Guid? comandoId,
        DateTimeOffset fechaHoraUtc,
        string modulo,
        string operacion,
        string entidad,
        string recursoId,
        ResultadoEventoOperacion resultado,
        string? motivo,
        Guid? autorizacionId,
        Guid? asientoId,
        string? comprobanteCodigo,
        string? detalleResumen)
    {
        EventoOperacionId = eventoOperacionId;
        SesionUsuarioId = sesionUsuarioId;
        UsuarioId = usuarioId;
        ComandoId = comandoId;
        FechaHoraUtc = fechaHoraUtc;
        Modulo = modulo;
        Operacion = operacion;
        Entidad = entidad;
        RecursoId = recursoId;
        Resultado = resultado;
        Motivo = motivo;
        AutorizacionId = autorizacionId;
        AsientoId = asientoId;
        ComprobanteCodigo = comprobanteCodigo;
        DetalleResumen = detalleResumen;
    }

    public Guid EventoOperacionId { get; }
    public Guid SesionUsuarioId { get; }
    public Guid UsuarioId { get; }
    public Guid? ComandoId { get; }
    public DateTimeOffset FechaHoraUtc { get; }
    public string Modulo { get; }
    public string Operacion { get; }
    public string Entidad { get; }
    public string RecursoId { get; }
    public ResultadoEventoOperacion Resultado { get; }
    public string? Motivo { get; }
    public Guid? AutorizacionId { get; }
    public Guid? AsientoId { get; }
    public string? ComprobanteCodigo { get; }
    public string? DetalleResumen { get; }

    /// <summary>Crea y valida un evento funcional inmutable de auditoría.</summary>
    public static Resultado<EventoOperacionAuditoria> Crear(
        Guid eventoOperacionId,
        Guid sesionUsuarioId,
        Guid usuarioId,
        Guid? comandoId,
        DateTimeOffset fechaHoraUtc,
        string modulo,
        string operacion,
        string entidad,
        string recursoId,
        ResultadoEventoOperacion resultado,
        string? motivo = null,
        Guid? autorizacionId = null,
        Guid? asientoId = null,
        string? comprobanteCodigo = null,
        string? detalleResumen = null)
    {
        if (eventoOperacionId == Guid.Empty || sesionUsuarioId == Guid.Empty || usuarioId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-EVENTO-IDENTIDAD", "El evento de auditoría requiere identificador, sesión y usuario válidos.");
        }

        var mod = TextoObligatorio.Validar(modulo, 60, "E-AUD-MODULO", "módulo");
        if (mod.EsFallo)
        {
            return mod.Error;
        }

        var op = TextoObligatorio.Validar(operacion, 120, "E-AUD-OPERACION", "operación");
        if (op.EsFallo)
        {
            return op.Error;
        }

        var ent = TextoObligatorio.Validar(entidad, 80, "E-AUD-ENTIDAD", "entidad");
        if (ent.EsFallo)
        {
            return ent.Error;
        }

        var rec = TextoObligatorio.Validar(recursoId, 80, "E-AUD-RECURSO", "recurso");
        if (rec.EsFallo)
        {
            return rec.Error;
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivoLimpio is { Length: > 500 })
        {
            motivoLimpio = motivoLimpio[..500];
        }

        var comprobanteLimpio = string.IsNullOrWhiteSpace(comprobanteCodigo) ? null : comprobanteCodigo.Trim();
        if (comprobanteLimpio is { Length: > 80 })
        {
            comprobanteLimpio = comprobanteLimpio[..80];
        }

        var detalleLimpio = string.IsNullOrWhiteSpace(detalleResumen) ? null : detalleResumen.Trim();
        if (detalleLimpio is { Length: > 2000 })
        {
            detalleLimpio = detalleLimpio[..2000];
        }

        return new EventoOperacionAuditoria(
            eventoOperacionId,
            sesionUsuarioId,
            usuarioId,
            comandoId,
            fechaHoraUtc,
            mod.Valor,
            op.Valor,
            ent.Valor,
            rec.Valor,
            resultado,
            motivoLimpio,
            autorizacionId,
            asientoId,
            comprobanteLimpio,
            detalleLimpio);
    }

    public static EventoOperacionAuditoria Reconstruir(
        Guid eventoOperacionId,
        Guid sesionUsuarioId,
        Guid usuarioId,
        Guid? comandoId,
        DateTimeOffset fechaHoraUtc,
        string modulo,
        string operacion,
        string entidad,
        string recursoId,
        ResultadoEventoOperacion resultado,
        string? motivo,
        Guid? autorizacionId,
        Guid? asientoId,
        string? comprobanteCodigo,
        string? detalleResumen) =>
        new(
            eventoOperacionId,
            sesionUsuarioId,
            usuarioId,
            comandoId,
            fechaHoraUtc,
            modulo,
            operacion,
            entidad,
            recursoId,
            resultado,
            motivo,
            autorizacionId,
            asientoId,
            comprobanteCodigo,
            detalleResumen);
}
