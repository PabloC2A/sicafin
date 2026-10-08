namespace SICAFIN.Domain.Notificaciones;

public enum TipoNotificacion
{
    CuotaVencida = 1,
    CreditoPorAprobar = 2,
    TurnoSinCerrar = 3,
    /// <summary>Reservado: recordatorio de cierre de período por agencia
    /// (requiere alcance multi-agencia en el buzón; la UI ya lo mapea).</summary>
    CierrePendiente = 4,
    ProvisionGenerada = 5
}
