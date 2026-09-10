using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class SolicitudReestructuraRepositorio : ISolicitudReestructuraRepositorio
{
    private readonly SicafinDbContext _context;
    public SolicitudReestructuraRepositorio(SicafinDbContext context) => _context = context;

    public async Task<SolicitudReestructura?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => await _context.SolicitudesReestructura.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<SolicitudReestructura>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await _context.SolicitudesReestructura.Where(s => s.CreditoId == creditoId).ToListAsync(ct);

    public async Task AgregarAsync(SolicitudReestructura solicitud, CancellationToken ct = default)
        => await _context.SolicitudesReestructura.AddAsync(solicitud, ct);

    public void Actualizar(SolicitudReestructura solicitud) => _context.SolicitudesReestructura.Update(solicitud);
}

internal sealed class NotificacionRepositorio : INotificacionRepositorio
{
    private readonly SicafinDbContext _context;
    public NotificacionRepositorio(SicafinDbContext context) => _context = context;

    public async Task AgregarAsync(Notificacion notificacion, CancellationToken ct = default)
        => await _context.Notificaciones.AddAsync(notificacion, ct);

    public async Task<IReadOnlyList<Notificacion>> ListarPendientesAsync(Guid sucursalId, CancellationToken ct = default)
        => await _context.Notificaciones
            .Where(n => n.SucursalId == sucursalId && !n.Leida)
            .OrderByDescending(n => n.Fecha)
            .ToListAsync(ct);

    public async Task<Notificacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
        => await _context.Notificaciones.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task<bool> ExistePendienteAsync(Guid referenciaId, TipoNotificacion tipo, CancellationToken ct = default)
        => await _context.Notificaciones.AnyAsync(
            n => n.ReferenciaId == referenciaId && n.Tipo == tipo && !n.Leida, ct);

    public void Actualizar(Notificacion notificacion) => _context.Notificaciones.Update(notificacion);
}

internal sealed class CarteraRepositorios :
    IHistorialOficialRepositorio, IVerificacionBuroRepositorio
{
    private readonly SicafinDbContext _context;
    public CarteraRepositorios(SicafinDbContext context) => _context = context;

    public async Task AgregarAsync(HistorialOficialCredito historial, CancellationToken ct = default)
        => await _context.HistorialOficiales.AddAsync(historial, ct);

    public async Task<IReadOnlyList<HistorialOficialCredito>> ListarPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
        => await _context.HistorialOficiales.Where(h => h.CreditoId == creditoId).ToListAsync(ct);

    async Task IVerificacionBuroRepositorio.AgregarAsync(VerificacionBuro verificacion, CancellationToken ct)
        => await _context.VerificacionesBuro.AddAsync(verificacion, ct);

    async Task<IReadOnlyList<VerificacionBuro>> IVerificacionBuroRepositorio.ListarPorCreditoAsync(Guid creditoId, CancellationToken ct)
        => await _context.VerificacionesBuro.Where(v => v.CreditoId == creditoId).ToListAsync(ct);
}
