using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Notificaciones;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class NotificacionRepositorio(SicafinDbContext context) : RepositorioBase<Notificacion>(context), INotificacionRepositorio
{

    public async Task<IReadOnlyList<Notificacion>> ListarPendientesAsync(
        Guid sucursalId, Guid usuarioId, IReadOnlyCollection<TipoNotificacion> tiposAutorizados, CancellationToken ct = default)
        => await Consultables(usuarioId, tiposAutorizados)
            .Where(n => n.SucursalId == sucursalId && !n.Leida)
            .OrderByDescending(n => n.Fecha)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Notificacion>> ListarLeidasAsync(Guid usuarioId, IReadOnlyCollection<TipoNotificacion> tiposAutorizados,
        DateOnly? desde, DateOnly? hasta, int desplazamiento, int limite, CancellationToken ct = default)
    {
        var consulta = Consultables(usuarioId, tiposAutorizados).Where(n => n.Leida);
        if (desde is { } inicio) consulta = consulta.Where(n => n.Fecha >= inicio);
        if (hasta is { } fin) consulta = consulta.Where(n => n.Fecha <= fin);
        return await consulta.OrderByDescending(n => n.LeidaEn).ThenByDescending(n => n.Fecha).ThenBy(n => n.Id)
            .Skip(desplazamiento).Take(limite).ToListAsync(ct);
    }

    private IQueryable<Notificacion> Consultables(Guid usuarioId, IReadOnlyCollection<TipoNotificacion> tiposAutorizados)
        => Set.AsNoTracking().Where(n => (n.UsuarioDestinoId == null || n.UsuarioDestinoId == usuarioId)
            && tiposAutorizados.Contains(n.Tipo));

    public async Task<Notificacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => await Set.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task<bool> ExistePendienteAsync(Guid referenciaId, TipoNotificacion tipo, CancellationToken ct = default)
        => await Set.AnyAsync(
            n => n.ReferenciaId == referenciaId && n.Tipo == tipo && !n.Leida, ct);
}
