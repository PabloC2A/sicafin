namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>Datos de una sesión abierta para revalidar dentro de la transacción.</summary>
public sealed record SesionParaDesbloqueo(Guid UsuarioId, DateTimeOffset InicioUtc, string Ip, string Dispositivo);

/// <summary>Consulta y actualiza la sesión abierta dentro de la transacción.</summary>
public interface IRepositorioDesbloqueoSesion
{
    /// <summary>Obtiene una sesión exitosa abierta en la transacción vigente.</summary>
    Task<SesionParaDesbloqueo?> ObtenerSesionAbierta(
        ITransaccionUnidadDeTrabajo transaccion, Guid sesionId, CancellationToken ct = default);

    /// <summary>Cierra una sesión abierta registrando su marca de finalización.</summary>
    Task CerrarSesion(
        ITransaccionUnidadDeTrabajo transaccion, Guid sesionId, DateTimeOffset finUtc, CancellationToken ct = default);

    /// <summary>Cierra todas las sesiones exitosas abiertas de un usuario y devuelve sus identificadores.</summary>
    Task<IReadOnlyList<Guid>> CerrarSesionesAbiertasDeUsuario(
        ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, DateTimeOffset finUtc, CancellationToken ct = default);
}

/// <summary>Controla actividad y estado de bloqueo en memoria de una sesión vigente.</summary>
public interface IActividadDesbloqueoSesion
{
    /// <summary>Comprueba la actividad sin renovarla.</summary>
    bool EsActividadVigente(Guid sesionId);

    /// <summary>Renueva la actividad si la sesión permanece rastreada y no ha vencido.</summary>
    bool RenovarActividad(Guid sesionId);

    /// <summary>Marca como bloqueada una sesión activa y vigente.</summary>
    bool MarcarBloqueada(Guid sesionId);

    /// <summary>Quita el bloqueo y renueva la actividad si la sesión sigue vigente.</summary>
    bool DesbloquearYRenovar(Guid sesionId);

    /// <summary>Revoca la sesión anterior y registra actividad para la nueva sesión rotada.</summary>
    bool RotarActividad(Guid sesionAnteriorId, Guid nuevaSesionId);

    /// <summary>Elimina de memoria las sesiones indicadas y su estado de bloqueo.</summary>
    void RevocarSesiones(IEnumerable<Guid> sesionesIds);
}
