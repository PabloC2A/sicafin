using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ClienteRepositorio : IClienteRepositorio
{
    private readonly SicafinDbContext _context;

    public ClienteRepositorio(SicafinDbContext context)
    {
        _context = context;
    }

    public async Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Clientes
            .Include(s => s.Identificadores)
            .Include(s => s.Direcciones)
            .Include(s => s.Familiares)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<Cliente?> ObtenerPorDocumentoAsync(string numeroDocumento, CancellationToken ct = default)
    {
        return await _context.Clientes
            .Include(s => s.Identificadores)
            .Include(s => s.Direcciones)
            .Include(s => s.Familiares)
            .FirstOrDefaultAsync(
            s => s.NumeroDocumento == numeroDocumento, ct);
    }

    public async Task<Cliente?> ObtenerPorNumeroClienteAsync(string numeroCliente, CancellationToken ct = default)
    {
        return await _context.Clientes
            .Include(s => s.Identificadores)
            .Include(s => s.Direcciones)
            .Include(s => s.Familiares)
            .FirstOrDefaultAsync(
            s => s.NumeroCliente == numeroCliente, ct);
    }

    public async Task<Cliente?> ObtenerPorIdentificadorAsync(TipoDocumento tipo, string numero, CancellationToken ct = default)
    {
        var n = (numero ?? string.Empty).Trim();
        var identificador = await _context.IdentificadoresCliente
            .FirstOrDefaultAsync(i => i.TipoDocumento == tipo && i.Numero == n && i.Estado == EstadoIdentificador.Activo, ct);
        if (identificador is null)
            return null;

        return await ObtenerPorIdAsync(identificador.ClienteId, ct);
    }

    public async Task<bool> TieneClientesVigentesAsync(Guid oficialId, CancellationToken ct = default) =>
        await _context.Clientes.AnyAsync(
            s => s.OficialId == oficialId &&
                 s.Estado != EstadoCliente.Cerrado &&
                 s.Estado != EstadoCliente.Rechazado &&
                 s.Estado != EstadoCliente.Retirado, ct);

    public async Task AgregarAsync(Cliente cliente, CancellationToken ct = default)
    {
        await _context.Clientes.AddAsync(cliente, ct);
    }

    public void Actualizar(Cliente cliente)
    {
        _context.Clientes.Update(cliente);
    }

    public async Task<(IReadOnlyList<Cliente> Items, int Total)> ListarAsync(
        string? busqueda = null,
        EstadoCliente? estado = null,
        int pagina = 1,
        int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        var query = _context.Clientes.AsQueryable();

        if (estado.HasValue)
            query = query.Where(s => s.Estado == estado.Value);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim().ToLower();
            query = query.Where(s =>
                s.Nombres.ToLower().Contains(termino) ||
                s.Apellidos.ToLower().Contains(termino) ||
                s.NumeroDocumento.Contains(termino) ||
                s.NumeroCliente.ToLower().Contains(termino));
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(s => s.Apellidos)
            .ThenBy(s => s.Nombres)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(ct);

        return (items, total);
    }
}
