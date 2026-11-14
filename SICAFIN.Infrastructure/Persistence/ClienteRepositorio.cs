using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ClienteRepositorio(SicafinDbContext context) : RepositorioBase<Cliente>(context), IClienteRepositorio
{
    private IQueryable<Cliente> ConAgregados() =>
        Set.AsSplitQuery()
           .Include(s => s.Identificadores)
           .Include(s => s.Direcciones)
           .Include(s => s.Familiares)
           .Include(s => s.HistorialEstados);

    public async Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        return await ConAgregados()
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<Cliente?> ObtenerPorDocumentoAsync(string numeroDocumento, CancellationToken ct = default)
    {
        return await ConAgregados()
            .FirstOrDefaultAsync(
            s => s.NumeroDocumento == numeroDocumento, ct);
    }

    public async Task<Cliente?> ObtenerPorNumeroClienteAsync(string numeroCliente, CancellationToken ct = default)
    {
        return await ConAgregados()
            .FirstOrDefaultAsync(
            s => s.NumeroCliente == numeroCliente, ct);
    }

    public async Task<Cliente?> ObtenerPorIdentificadorAsync(TipoDocumento tipo, string numero, CancellationToken ct = default)
    {
        var n = (numero ?? string.Empty).Trim();
        return await ConAgregados()
            .FirstOrDefaultAsync(c => c.Identificadores.Any(i => i.TipoDocumento == tipo && i.Numero == n && i.Estado == EstadoIdentificador.Activo), ct);
    }

    public async Task<bool> TieneClientesVigentesAsync(Guid oficialId, CancellationToken ct = default) =>
        await Set.AnyAsync(
            s => s.OficialId == oficialId &&
                 s.Estado != EstadoCliente.Cerrado &&
                 s.Estado != EstadoCliente.Rechazado &&
                 s.Estado != EstadoCliente.Retirado, ct);

    public async Task<IReadOnlyDictionary<EstadoCliente, int>> ContarPorEstadoAsync(CancellationToken ct = default)
    {
        var cantidades = await Set.AsNoTracking()
            .GroupBy(cliente => cliente.Estado)
            .Select(grupo => new { Estado = grupo.Key, Cantidad = grupo.Count() })
            .ToListAsync(ct);
        return cantidades.ToDictionary(x => x.Estado, x => x.Cantidad);
    }

    public async Task<(IReadOnlyList<Cliente> Items, int Total)> ListarAsync(
        string? busqueda = null,
        EstadoCliente? estado = null,
        int pagina = 1,
        int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().AsQueryable();

        if (estado.HasValue)
            query = query.Where(s => s.Estado == estado.Value);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var termino = busqueda.Trim().ToLowerInvariant();
            var patron = "%" + termino.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(s =>
                // LIKE en SQLite ignora mayúsculas ASCII. Completar las letras españolas
                // permite buscar el nombre completo; el patrón escapa comodines del usuario.
                EF.Functions.Like((s.Nombres + " " + s.Apellidos)
                    .Replace("Á", "á").Replace("É", "é").Replace("Í", "í").Replace("Ó", "ó")
                    .Replace("Ú", "ú").Replace("Ü", "ü").Replace("Ñ", "ñ"), patron, "\\") ||
                EF.Functions.Like(s.NumeroDocumento, patron, "\\") ||
                EF.Functions.Like(s.NumeroCliente, patron, "\\"));
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(s => s.Apellidos)
            .ThenBy(s => s.Nombres)
            .ThenBy(s => s.Id)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync(ct);

        return (items, total);
    }
}
