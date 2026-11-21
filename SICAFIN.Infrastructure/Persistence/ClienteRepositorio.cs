using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Clientes;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ClienteRepositorio(SicafinDbContext context) : RepositorioBase<Cliente>(context),
    IClienteRepositorio, ISociosOperativosConsulta, IAltasSociosInicioConsulta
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

    public async Task<IReadOnlyList<GrupoSociosInicioDto>> ContarAltasPorFechaYEstadoAsync(CancellationToken ct) =>
        await Set.AsNoTracking()
            .GroupBy(socio => new { socio.FechaIngreso, socio.Estado })
            .OrderBy(grupo => grupo.Key.FechaIngreso)
            .ThenBy(grupo => grupo.Key.Estado)
            .Select(grupo => new GrupoSociosInicioDto(grupo.Key.FechaIngreso, grupo.Key.Estado, grupo.Count()))
            .ToListAsync(ct);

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

        query = FiltrarBusqueda(query, busqueda);
        var total = await query.CountAsync(ct);
        var desplazamiento = Math.Max(0L, (long)pagina - 1) * tamanoPagina;
        if (desplazamiento >= total) return ([], total);

        var items = await OrdenarPagina(query, busqueda, total)
            .Skip((int)desplazamiento)
            .Take(tamanoPagina)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<ListaPaginada<SocioOperativoDto>> BuscarAsync(string? busqueda, int pagina, int tamanoPagina, CancellationToken ct)
    {
        var query = FiltrarBusqueda(Set.AsNoTracking(), busqueda);
        var total = await query.CountAsync(ct);
        var totalPaginas = (int)Math.Ceiling(total / (double)tamanoPagina);
        var paginaEfectiva = Math.Min(pagina, Math.Max(1, totalPaginas));
        if (total == 0) return new ListaPaginada<SocioOperativoDto>([], 0, 1, tamanoPagina, 0);

        var items = await Identificar(OrdenarPagina(query, busqueda, total).Skip((paginaEfectiva - 1) * tamanoPagina).Take(tamanoPagina))
            .ToListAsync(ct);
        return new ListaPaginada<SocioOperativoDto>(items, total, paginaEfectiva, tamanoPagina, totalPaginas);
    }

    public Task<SocioOperativoDto?> ObtenerAsync(Guid clienteId, CancellationToken ct) =>
        Identificar(Set.AsNoTracking().Where(s => s.Id == clienteId)).SingleOrDefaultAsync(ct);

    private static IQueryable<SocioOperativoDto> Identificar(IQueryable<Cliente> query) =>
        query.Select(s => new SocioOperativoDto(s.Id, s.NumeroCliente, s.NumeroDocumento, s.Nombres + " " + s.Apellidos, s.Estado.ToString())
            { Iniciales = FormarIniciales(s.Nombres, s.Apellidos) });

    private static string FormarIniciales(string nombres, string apellidos) =>
        string.Concat(nombres.AsSpan(0, Math.Min(1, nombres.Length)),
            apellidos.AsSpan(0, Math.Min(1, apellidos.Length))).ToUpperInvariant();

    private static IOrderedQueryable<Cliente> OrdenarPagina(IQueryable<Cliente> query, string? busqueda, int total)
    {
        // Un filtro de subcadena muy selectivo puede hacer que SQLite recorra el índice de orden
        // y salte a toda la tabla. La misma clave de orden como expresión permite ordenar solo las coincidencias.
        if (!string.IsNullOrWhiteSpace(busqueda) && total <= 100)
            return query.OrderBy(s => s.Apellidos + "").ThenBy(s => s.Nombres).ThenBy(s => s.Id);

        return query.OrderBy(s => s.Apellidos).ThenBy(s => s.Nombres).ThenBy(s => s.Id);
    }

    private static IQueryable<Cliente> FiltrarBusqueda(IQueryable<Cliente> query, string? busqueda)
    {
        if (string.IsNullOrWhiteSpace(busqueda)) return query;

        var termino = busqueda.Trim().ToLowerInvariant();
        var patron = "%" + termino.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        if (termino.IndexOfAny("áéíóúüñ".AsSpan()) < 0)
        {
            return query.Where(s =>
                EF.Functions.Like(s.Nombres + " " + s.Apellidos, patron, "\\") ||
                EF.Functions.Like(s.NumeroDocumento, patron, "\\") ||
                EF.Functions.Like(s.NumeroCliente, patron, "\\"));
        }

        return query.Where(s =>
            // SQLite LIKE solo ignora mayúsculas ASCII. Se normalizan también las letras españolas.
            EF.Functions.Like((s.Nombres + " " + s.Apellidos)
                .Replace("Á", "á").Replace("É", "é").Replace("Í", "í").Replace("Ó", "ó")
                .Replace("Ú", "ú").Replace("Ü", "ü").Replace("Ñ", "ñ"), patron, "\\") ||
            EF.Functions.Like(s.NumeroDocumento, patron, "\\") ||
            EF.Functions.Like(s.NumeroCliente, patron, "\\"));
    }
}
