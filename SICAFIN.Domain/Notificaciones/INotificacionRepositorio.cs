namespace SICAFIN.Domain.Notificaciones;

public interface INotificacionRepositorio
{
    Task AgregarAsync(Notificacion notificacion, CancellationToken ct = default);
    Task<IReadOnlyList<Notificacion>> ListarPendientesAsync(
        Guid sucursalId, Guid usuarioId, IReadOnlyCollection<TipoNotificacion> tiposAutorizados, CancellationToken ct = default);
    Task<IReadOnlyList<Notificacion>> ListarLeidasAsync(Guid usuarioId, IReadOnlyCollection<TipoNotificacion> tiposAutorizados,
        DateOnly? desde, DateOnly? hasta, int desplazamiento, int limite, CancellationToken ct = default);
    Task<Notificacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    void Actualizar(Notificacion notificacion);
    /// <summary>Evita avisar dos veces lo mismo (mora diaria idempotente).</summary>
    Task<bool> ExistePendienteAsync(Guid referenciaId, TipoNotificacion tipo, CancellationToken ct = default);
}
