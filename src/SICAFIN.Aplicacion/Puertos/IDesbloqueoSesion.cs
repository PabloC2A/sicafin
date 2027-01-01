namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>Datos de una sesión abierta para revalidar dentro de la transacción.</summary>
public sealed record SesionParaDesbloqueo(Guid UsuarioId, DateTimeOffset InicioUtc, string Ip, string Dispositivo);

/// <summary>Consulta la sesión abierta sin modificar su registro.</summary>
public interface IRepositorioDesbloqueoSesion
{
    /// <summary>Obtiene una sesión exitosa abierta en la transacción vigente.</summary>
    Task<SesionParaDesbloqueo?> ObtenerSesionAbierta(
        ITransaccionUnidadDeTrabajo transaccion, Guid sesionId, CancellationToken ct = default);
}

/// <summary>Renueva únicamente la actividad de una sesión todavía vigente.</summary>
public interface IActividadDesbloqueoSesion
{
    /// <summary>Comprueba la actividad sin renovarla.</summary>
    bool EsActividadVigente(Guid sesionId);

    /// <summary>Renueva la actividad si la sesión permanece rastreada y no ha vencido.</summary>
    bool RenovarActividad(Guid sesionId);
}
