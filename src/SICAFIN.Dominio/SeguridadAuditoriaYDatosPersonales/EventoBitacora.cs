using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>Evento de la bitácora y su asociación inmutable a un sello.</summary>
public sealed class EventoBitacora
{
    /// <summary>Reconstruye un evento con los datos registrados en la bitácora.</summary>
    public EventoBitacora(long eventoId, Guid sesionUsuarioId, Guid politicaRetencionId,
        DateTimeOffset fechaHoraUtc, string tabla, string registroId, string accion,
        string? valorAnterior, string? valorNuevo, string? motivo, string? hashAnterior,
        string hashActual, Guid? selloId)
    {
        EventoId = eventoId;
        SesionUsuarioId = sesionUsuarioId;
        PoliticaRetencionId = politicaRetencionId;
        FechaHoraUtc = fechaHoraUtc;
        Tabla = tabla;
        RegistroId = registroId;
        Accion = accion;
        ValorAnterior = valorAnterior;
        ValorNuevo = valorNuevo;
        Motivo = motivo;
        HashAnterior = hashAnterior;
        HashActual = hashActual;
        SelloId = selloId;
    }

    /// <summary>Identificador del evento.</summary>
    public long EventoId { get; }
    /// <summary>Sesión que originó el evento.</summary>
    public Guid SesionUsuarioId { get; }
    /// <summary>Política de retención aplicable.</summary>
    public Guid PoliticaRetencionId { get; }
    /// <summary>Fecha y hora del evento.</summary>
    public DateTimeOffset FechaHoraUtc { get; }
    /// <summary>Tabla auditada.</summary>
    public string Tabla { get; }
    /// <summary>Registro auditado.</summary>
    public string RegistroId { get; }
    /// <summary>Acción auditada.</summary>
    public string Accion { get; }
    /// <summary>Valor anterior, si existe.</summary>
    public string? ValorAnterior { get; }
    /// <summary>Valor nuevo, si existe.</summary>
    public string? ValorNuevo { get; }
    /// <summary>Motivo, si existe.</summary>
    public string? Motivo { get; }
    /// <summary>Huella anterior, si existe.</summary>
    public string? HashAnterior { get; }
    /// <summary>Huella actual.</summary>
    public string HashActual { get; }
    /// <summary>Sello asociado, si existe.</summary>
    public Guid? SelloId { get; private set; }

    /// <summary>Asocia una sola vez el evento a un sello.</summary>
    public Resultado Sellar(Guid selloId)
    {
        if (SelloId is not null)
        {
            return Error.Funcional(CodigosError.Aud009, "El evento ya fue sellado.");
        }

        if (selloId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-SELLO-ID", "El identificador del sello es obligatorio.");
        }

        SelloId = selloId;
        return Resultado.Exito();
    }
}
