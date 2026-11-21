using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class CuentaAporteRepositorio(SicafinDbContext context) : RepositorioBase<CuentaAporte>(context),
    ICuentaAporteRepositorio, ICuentasConExcedenteConsulta
{
    public async Task<CuentaAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        await Set.Include(c => c.Movimientos).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<CuentaAporte?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default)
    {
        var n = (numeroCuenta ?? string.Empty).Trim();
        return await Set.Include(c => c.Movimientos).FirstOrDefaultAsync(c => c.NumeroCuenta == n, ct);
    }

    public async Task<IReadOnlyList<CuentaAporte>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default) =>
        await Set
            .AsNoTracking()
            .Include(c => c.Movimientos)
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.FechaApertura)
            .ToListAsync(ct);

    public async Task<bool> ExisteDividendoDelEjercicioAsync(int ejercicio, CancellationToken ct = default) =>
        await Set.AsNoTracking().AnyAsync(
            c => c.Movimientos.Any(m => m.Tipo == TipoMovimientoAporte.Dividendo && m.Ejercicio == ejercicio), ct);

    // Sin AsNoTracking: el reparto de excedentes muta las cuentas y guarda sus movimientos owned.
    public async Task<IReadOnlyList<CuentaAporte>> ListarActivasAsync(CancellationToken ct = default) =>
        await Set
            .Where(c => c.Estado == EstadoCuentaAporte.Activa)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<FilaExcedenteDto>> ListarAsync(CancellationToken ct) =>
        await (from cuenta in Set.AsNoTracking()
               join cliente in Contexto.Clientes.AsNoTracking() on cuenta.ClienteId equals cliente.Id
               where cuenta.Estado == EstadoCuentaAporte.Activa && cuenta.ExcedentePorPagar > 0
               orderby cuenta.NumeroCuenta
               select new FilaExcedenteDto(cuenta.Id, cuenta.NumeroCuenta, cuenta.ClienteId, cuenta.Certificados,
                   cuenta.ExcedentePorPagar, cliente.Nombres + " " + cliente.Apellidos)).ToListAsync(ct);
}
