using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CargoClienteRepositorio : ICargoClienteRepositorio
{
    private readonly SicafinDbContext _context;

    public CargoClienteRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<CargoCliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _context.CargosCliente.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CargoCliente>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await _context.CargosCliente
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.CreadoEn)
            .ToListAsync(ct);

    public async Task<bool> ExistePendienteAsync(Guid clienteId, Guid cargoId, CancellationToken ct = default) =>
        await _context.CargosCliente.AnyAsync(
            c => c.ClienteId == clienteId && c.CargoId == cargoId && c.Estado == EstadoCargoCliente.Pendiente, ct);

    public async Task AgregarAsync(CargoCliente cargo, CancellationToken ct = default) =>
        await _context.CargosCliente.AddAsync(cargo, ct);

    public void Actualizar(CargoCliente cargo) =>
        _context.CargosCliente.Update(cargo);
}
