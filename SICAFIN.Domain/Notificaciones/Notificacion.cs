using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Notificaciones;

/// <summary>
/// Buzón persistente por agencia/usuario (equiv. NotificationData de Fineract,
/// sin push): avisa cuota vencida, crédito por aprobar, turno sin cerrar.
/// Solo-insert + MarcarLeida (State).
/// </summary>
public sealed class Notificacion : AgregadoRaiz
{
    public Guid? UsuarioDestinoId { get; private set; }
    public Guid SucursalId { get; private set; }
    public TipoNotificacion Tipo { get; private set; }
    public Guid? ReferenciaId { get; private set; }
    public string Mensaje { get; private set; } = null!;
    public bool Leida { get; private set; }
    public DateTime? LeidaEn { get; private set; }
    public DateOnly Fecha { get; private set; }

    private Notificacion() { }

    public static Notificacion Crear(
        Guid sucursalId,
        TipoNotificacion tipo,
        string mensaje,
        DateOnly fecha,
        Guid? usuarioDestinoId = null,
        Guid? referenciaId = null)
    {
        if (sucursalId == Guid.Empty)
            throw new DomainException("La agencia es obligatoria.");
        if (string.IsNullOrWhiteSpace(mensaje))
            throw new DomainException("El mensaje es obligatorio.");

        return new Notificacion
        {
            SucursalId = sucursalId,
            Tipo = tipo,
            Mensaje = mensaje.Trim(),
            Fecha = fecha,
            UsuarioDestinoId = usuarioDestinoId == Guid.Empty ? null : usuarioDestinoId,
            ReferenciaId = referenciaId == Guid.Empty ? null : referenciaId
        };
    }

    public void MarcarLeida()
    {
        if (Leida) return;
        Leida = true;
        LeidaEn = DateTime.UtcNow;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>Atajos de negocio para que Application no arme mensajes.</summary>
    public static Notificacion CuotaVencida(Guid sucursalId, string numeroCredito, int dias, DateOnly fecha, Guid? referenciaId = null)
    {
        if (dias < 0)
            throw new DomainException("Los días de atraso no pueden ser negativos.");

        return Crear(sucursalId, TipoNotificacion.CuotaVencida,
            $"Cuota vencida {numeroCredito} ({dias} días).", fecha, referenciaId: referenciaId);
    }

    public static Notificacion CreditoPorAprobar(Guid sucursalId, string numeroCredito, DateOnly fecha, Guid? referenciaId = null)
        => Crear(sucursalId, TipoNotificacion.CreditoPorAprobar,
            $"Crédito {numeroCredito} por aprobar.", fecha, referenciaId: referenciaId);

    public static Notificacion TurnoSinCerrar(Guid sucursalId, DateOnly fecha, Guid? referenciaId = null)
        => Crear(sucursalId, TipoNotificacion.TurnoSinCerrar, "Hay turno sin cerrar.", fecha, referenciaId: referenciaId);

    public static Notificacion ProvisionGenerada(Guid sucursalId, string numeroCredito, string rango, DateOnly fecha, Guid? referenciaId = null)
        => Crear(sucursalId, TipoNotificacion.ProvisionGenerada,
            $"Provisión generada {numeroCredito} ({rango}).", fecha, referenciaId: referenciaId);
}
