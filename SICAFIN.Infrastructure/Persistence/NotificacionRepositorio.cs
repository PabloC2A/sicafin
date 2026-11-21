using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class NotificacionRepositorio(SicafinDbContext context) : RepositorioBase<Notificacion>(context), INotificacionRepositorio
{

    public async Task<IReadOnlyList<Notificacion>> ListarPendientesAsync(Guid sucursalId, Guid usuarioId, CancellationToken ct = default)
        => await Set
            .AsNoTracking()
            .Where(n => n.SucursalId == sucursalId && !n.Leida && (n.UsuarioDestinoId == null || n.UsuarioDestinoId == usuarioId))
            .OrderByDescending(n => n.Fecha)
            .ToListAsync(ct);

    public async Task<Notificacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => await Set.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task<bool> ExistePendienteAsync(Guid referenciaId, TipoNotificacion tipo, CancellationToken ct = default)
        => await Set.AnyAsync(
            n => n.ReferenciaId == referenciaId && n.Tipo == tipo && !n.Leida, ct);
}
