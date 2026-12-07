using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>Solicitud de segunda persona; resolverla nunca ejecuta la intención financiera (SCRUM-50).</summary>
public sealed record SolicitudAprobacion(
    Guid SolicitudId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    DateTimeOffset FechaSolicitud,
    DateTimeOffset? FechaResolucion,
    Guid? IntencionFinancieraId,
    string? MotivoRechazo = null)
{
    /// <summary>Autoriza una intención pendiente sin producir efectos financieros.</summary>
    public Resultado<SolicitudAprobacion> Aprobar(Guid supervisorId, DateTimeOffset fecha) =>
        Resolver(supervisorId, fecha, "APROBADA", null);

    /// <summary>Rechaza una intención pendiente y exige una explicación consultable.</summary>
    public Resultado<SolicitudAprobacion> Rechazar(Guid supervisorId, DateTimeOffset fecha, string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length > 2000)
        {
            return Error.Funcional("E-AUD-MOTIVO", "Ingrese un motivo de rechazo de hasta 2000 caracteres.");
        }

        return Resolver(supervisorId, fecha, "RECHAZADA", motivo.Trim());
    }

    private Resultado<SolicitudAprobacion> Resolver(Guid supervisorId, DateTimeOffset fecha, string estado, string? motivo)
    {
        if (Estado != "PENDIENTE")
        {
            return Error.Funcional("E-AUD-011", "La solicitud ya tiene una resolución y no se puede modificar.");
        }

        if (supervisorId == Guid.Empty || supervisorId == SolicitanteId)
        {
            return Error.Funcional("E-AUD-AUTOAPROBACION", "La solicitud requiere un supervisor distinto del solicitante.");
        }

        if (IntencionFinancieraId is null || IntencionFinancieraId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-INTENCION", "La solicitud no tiene una intención financiera registrada.");
        }

        if (fecha < FechaSolicitud)
        {
            return Error.Funcional("E-AUD-FECHA", "La resolución no puede ser anterior a la solicitud.");
        }

        return this with { Estado = estado, AprobadorId = supervisorId, FechaResolucion = fecha.ToUniversalTime(), MotivoRechazo = motivo };
    }
}
