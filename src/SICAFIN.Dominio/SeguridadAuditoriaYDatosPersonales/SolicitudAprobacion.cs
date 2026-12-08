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

    /// <summary>Valida que una solicitud aprobada no haya sido consumida ni haya expirado antes de materializarla.</summary>
    public Resultado ValidarParaEjecucion(
        DateTimeOffset ahoraUtc,
        TimeSpan? vigenciaMaxima = null,
        bool yaConsumida = false)
    {
        if (!string.Equals(Estado?.Trim(), "APROBADA", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional("E-AUD-NO-APROBADA", "La solicitud de doble firma no se encuentra aprobada.");
        }

        if (yaConsumida)
        {
            return Error.Funcional("E-AUD-CONSUMIDA", "La solicitud de doble firma ya fue consumida y no puede reutilizarse.");
        }

        if (ahoraUtc == default || FechaResolucion is not { } resueltaUtc)
        {
            return Error.Funcional("E-AUD-FECHA", "La fecha de resolución o ejecución de la solicitud no es válida.");
        }

        if (vigenciaMaxima is { } ventana && ventana > TimeSpan.Zero && ahoraUtc.ToUniversalTime() - resueltaUtc.ToUniversalTime() > ventana)
        {
            return Error.Funcional("E-AUD-EXPIRADA", "La solicitud de doble firma expiró; genere una nueva solicitud.");
        }

        return Resultado.Exito();
    }

    private Resultado<SolicitudAprobacion> Resolver(Guid supervisorId, DateTimeOffset fecha, string estado, string? motivo)
    {
        if (!string.Equals(Estado?.Trim(), "PENDIENTE", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional("E-AUD-011", "La solicitud ya tiene una resolución y no se puede modificar.");
        }

        if (supervisorId == Guid.Empty || supervisorId == SolicitanteId || supervisorId == Usuario.UsuarioSistemaId)
        {
            return Error.Funcional("E-AUD-AUTOAPROBACION", "La solicitud requiere un supervisor humano distinto del solicitante.");
        }

        if (IntencionFinancieraId is null || IntencionFinancieraId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-INTENCION", "La solicitud no tiene una intención financiera registrada.");
        }

        if (fecha == default || FechaSolicitud == default || fecha.ToUniversalTime() < FechaSolicitud.ToUniversalTime())
        {
            return Error.Funcional("E-AUD-FECHA", "La resolución no puede ser anterior a la solicitud ni tener fecha inválida.");
        }

        return this with
        {
            Estado = estado,
            AprobadorId = supervisorId,
            FechaSolicitud = FechaSolicitud.ToUniversalTime(),
            FechaResolucion = fecha.ToUniversalTime(),
            MotivoRechazo = motivo,
        };
    }
}
