using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CargoClienteRepositorio(SicafinDbContext context) : RepositorioBase<CargoCliente>(context), ICargoClienteRepositorio
{
    public async Task<CargoCliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(c => c.Abonos).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CargoCliente>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Include(c => c.Abonos)
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.CreadoEn)
            .ToListAsync(ct);

    public async Task<bool> ExistePendienteAsync(Guid clienteId, Guid cargoId, CancellationToken ct = default) =>
        await Set.AnyAsync(
            c => c.ClienteId == clienteId && c.CargoId == cargoId && c.Estado == EstadoCargoCliente.Pendiente, ct);
}
