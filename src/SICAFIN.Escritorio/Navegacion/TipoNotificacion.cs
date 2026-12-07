namespace SICAFIN.Escritorio.Navegacion;

/// <summary>Severidad visual de la notificación flotante mostrada en la carcasa.</summary>
public enum TipoNotificacion
{
    /// <summary>Operación confirmada exitosamente.</summary>
    Exito,

    /// <summary>Error funcional, validación o rechazo del servicio.</summary>
    Error,

    /// <summary>Aviso informativo general.</summary>
    Informacion,

    /// <summary>Advertencia operativa o acción pendiente.</summary>
    Advertencia,
}
