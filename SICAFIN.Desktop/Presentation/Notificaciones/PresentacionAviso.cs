namespace SICAFIN.Desktop.Presentation.Notificaciones;

internal static class PresentacionAviso
{
    public static bool RequiereRevision(string tipo) =>
        tipo is "CuotaVencida" or "CreditoPorAprobar" or "TurnoSinCerrar" or "CierrePendiente";

    public static string Titulo(string tipo) => tipo switch
    {
        "CuotaVencida" => "Cuota vencida",
        "CreditoPorAprobar" => "Crédito por aprobar",
        "TurnoSinCerrar" => "Turno sin cerrar",
        "CierrePendiente" => "Cierre pendiente",
        "ProvisionGenerada" => "Provisión generada",
        _ => "Aviso del sistema",
    };
}
