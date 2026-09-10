using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class MoraCreditoRepositorios :
    IEtiquetaMoraRepositorio, IPausaMoraRepositorio, IProvisionCarteraRepositorio
{
    private readonly SicafinDbContext _context;

    public MoraCreditoRepositorios(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<EtiquetaMoraCredito?> ObtenerPorCreditoAsync(Guid creditoId, CancellationToken ct = default)
    {
        return await _context.EtiquetasMora.FirstOrDefaultAsync(e => e.CreditoId == creditoId, ct);
    }

    public async Task AgregarAsync(EtiquetaMoraCredito etiqueta, CancellationToken ct = default)
    {
        await _context.EtiquetasMora.AddAsync(etiqueta, ct);
    }

    public void Actualizar(EtiquetaMoraCredito etiqueta)
    {
        _context.EtiquetasMora.Update(etiqueta);
    }

    public async Task<IReadOnlyList<PausaMora>> ListarVigentesAsync(Guid creditoId, DateOnly fecha, CancellationToken ct = default)
    {
        return await _context.PausasMora
            .Where(p => p.CreditoId == creditoId && p.Desde <= fecha && p.Hasta >= fecha)
            .ToListAsync(ct);
    }

    async Task IPausaMoraRepositorio.AgregarAsync(PausaMora pausa, CancellationToken ct)
    {
        await _context.PausasMora.AddAsync(pausa, ct);
    }

    async Task IProvisionCarteraRepositorio.AgregarAsync(ProvisionCartera provision, CancellationToken ct)
    {
        await _context.ProvisionesCartera.AddAsync(provision, ct);
    }

    public async Task<IReadOnlyList<ProvisionCartera>> ListarPeriodoAsync(int anio, int mes, CancellationToken ct = default)
    {
        return await _context.ProvisionesCartera
            .Where(p => p.Anio == anio && p.Mes == mes)
            .ToListAsync(ct);
    }
}
