using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Reestructura / refinanciamiento formal (equiv. LoanRescheduleRequest de
/// Fineract, simplificado a 4-ojos): el oficial solicita, el gerente aprueba
/// y el sistema regenera solo las cuotas pendientes sobre el saldo de capital.
/// </summary>
public sealed class SolicitudReestructura : AgregadoRaiz
{
    public Guid CreditoId { get; private set; }
    public TipoReestructura Tipo { get; private set; }
    public int MesesExtra { get; private set; }
    public int MesesGracia { get; private set; }
    public decimal? NuevaTasaAnual { get; private set; }
    /// <summary>Solo se reprograman las cuotas con vencimiento desde esta fecha
    /// (equiv. rescheduleFromDate); null = todas las pendientes.</summary>
    public DateOnly? Desde { get; private set; }
    /// <summary>Si es falso, se conserva la tasa vigente aunque se informe otra.</summary>
    public bool RecalcularInteres { get; private set; } = true;
    public string Motivo { get; private set; } = null!;
    public string SolicitadoPor { get; private set; } = null!;
    public DateOnly FechaSolicitud { get; private set; }
    public EstadoSolicitudReestructura Estado { get; private set; }
    public string? AprobadoPor { get; private set; }
    public DateOnly? FechaAprobacion { get; private set; }
    public string? MotivoRechazo { get; private set; }

    private SolicitudReestructura() { }

    public static SolicitudReestructura Solicitar(
        Guid creditoId,
        TipoReestructura tipo,
        int mesesExtra,
        int mesesGracia,
        decimal? nuevaTasaAnual,
        string motivo,
        string solicitadoPor,
        DateOnly fechaSolicitud,
        DateOnly? desde = null,
        bool recalcularInteres = true)
    {
        if (creditoId == Guid.Empty)
            throw new DomainException("El crédito es obligatorio.");
        if (mesesExtra < 0 || mesesGracia < 0)
            throw new DomainException("Los meses no pueden ser negativos.");
        if (tipo == TipoReestructura.ExtensionPlazo && mesesExtra == 0)
            throw new DomainException("La extensión exige meses extra.");
        if (tipo == TipoReestructura.PeriodoGracia && mesesGracia == 0)
            throw new DomainException("La gracia exige meses de gracia.");
        if (nuevaTasaAnual.HasValue && (nuevaTasaAnual.Value < 0 || nuevaTasaAnual.Value > 100))
            throw new DomainException("La tasa debe estar entre 0 y 100%.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo es obligatorio.");
        if (string.IsNullOrWhiteSpace(solicitadoPor))
            throw new DomainException("El solicitante es obligatorio.");
        // Sin validación contra fechaSolicitud: el desde es fecha de cuota y
        // puede ser anterior; si no califica ninguna cuota, AplicarReestructura lanza.

        var solicitud = new SolicitudReestructura
        {
            CreditoId = creditoId,
            Tipo = tipo,
            MesesExtra = mesesExtra,
            MesesGracia = mesesGracia,
            NuevaTasaAnual = nuevaTasaAnual,
            Motivo = motivo.Trim(),
            SolicitadoPor = solicitadoPor.Trim(),
            FechaSolicitud = fechaSolicitud,
            Desde = desde,
            RecalcularInteres = recalcularInteres,
            Estado = EstadoSolicitudReestructura.Solicitada
        };
        solicitud.AgregarEvento(new Eventos.ReestructuraSolicitada(
            solicitud.Id, creditoId, motivo.Trim()));
        return solicitud;
    }

    public void Aprobar(string aprobadoPor, DateOnly fecha)
    {
        if (Estado != EstadoSolicitudReestructura.Solicitada)
            throw new DomainException("Solo se aprueban solicitudes pendientes.");
        if (string.IsNullOrWhiteSpace(aprobadoPor))
            throw new DomainException("El aprobador es obligatorio.");
        if (string.Equals(aprobadoPor.Trim(), SolicitadoPor, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("El aprobador debe ser distinto del solicitante (4-ojos).");

        AprobadoPor = aprobadoPor.Trim();
        FechaAprobacion = fecha;
        Estado = EstadoSolicitudReestructura.Aprobada;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Rechazar(string motivo, string usuarioId)
    {
        if (Estado != EstadoSolicitudReestructura.Solicitada)
            throw new DomainException("Solo se rechazan solicitudes pendientes.");
        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo del rechazo es obligatorio.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario que rechaza es obligatorio.");

        MotivoRechazo = motivo.Trim();
        ModificadoPor = usuarioId.Trim();
        Estado = EstadoSolicitudReestructura.Rechazada;
        ModificadoEn = DateTime.UtcNow;
    }

    public void MarcarAplicada(string usuarioId)
    {
        if (Estado != EstadoSolicitudReestructura.Aprobada)
            throw new DomainException("Solo se aplican solicitudes aprobadas.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario que aplica es obligatorio.");

        Estado = EstadoSolicitudReestructura.Aplicada;
        ModificadoPor = usuarioId.Trim();
        ModificadoEn = DateTime.UtcNow;
    }
}
