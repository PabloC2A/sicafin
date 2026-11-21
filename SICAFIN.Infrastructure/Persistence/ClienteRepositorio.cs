using System.Text;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Clientes;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ClienteRepositorio(SicafinDbContext context) : RepositorioBase<Cliente>(context),
    IClienteRepositorio, ISociosOperativosConsulta, IAltasSociosInicioConsulta
{
    private const int PrefijoOrdenado = 512;
    private const int LimitePaginaCercana = 64;
    private const int UmbralConteoDenso = 100_000;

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
        var termino = busqueda?.Trim().ToLowerInvariant();
        var (consulta, total) = await PrepararBusquedaAsync(termino, estado, ct);
        var desplazamiento = Math.Max(0L, (long)pagina - 1) * tamanoPagina;
        if (desplazamiento >= total) return ([], total);

        var items = await ObtenerPaginaAsync(consulta, termino, estado, total, (int)desplazamiento, tamanoPagina, q => q, ct);

        return (items, total);
    }

    public async Task<ListaPaginada<SocioOperativoDto>> BuscarAsync(string? busqueda, int pagina, int tamanoPagina, CancellationToken ct)
    {
        var termino = busqueda?.Trim().ToLowerInvariant();
        var (consulta, total) = await PrepararBusquedaAsync(termino, null, ct);
        var totalPaginas = (int)Math.Ceiling(total / (double)tamanoPagina);
        var paginaEfectiva = Math.Min(pagina, Math.Max(1, totalPaginas));
        if (total == 0) return new ListaPaginada<SocioOperativoDto>([], 0, 1, tamanoPagina, 0);

        var desplazamiento = (paginaEfectiva - 1) * tamanoPagina;
        var items = await ObtenerPaginaAsync(consulta, termino, null, total, desplazamiento, tamanoPagina, Identificar, ct);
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

    private static IOrderedQueryable<Cliente> OrdenarPorNombre(IQueryable<Cliente> query) =>
        query.OrderBy(s => s.Apellidos).ThenBy(s => s.Nombres).ThenBy(s => s.Id);

    private async Task<List<T>> ObtenerPaginaAsync<T>(
        IQueryable<Cliente> consulta, string? termino, EstadoCliente? estado,
        int total, int desplazamiento, int tamano, Func<IQueryable<Cliente>, IQueryable<T>> proyectar, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(termino) && total >= PrefijoOrdenado &&
            desplazamiento <= LimitePaginaCercana - tamano)
        {
            // Un prefijo del orden global solo se usa si contiene toda la página solicitada.
            var prefijo = OrdenarPorNombre(Set.AsNoTracking()).Take(PrefijoOrdenado);
            var filtrado = FiltrarLiteral(prefijo, termino, estado);
            var pagina = await proyectar(OrdenarPorNombre(filtrado).Skip(desplazamiento).Take(tamano)).ToListAsync(ct);
            if (pagina.Count == Math.Min(tamano, total - desplazamiento)) return pagina;
        }

        // Evita recorrer el índice de orden y saltar a toda la tabla en una búsqueda selectiva.
        var ordenada = !string.IsNullOrEmpty(termino) && total <= 100
            ? consulta.OrderBy(s => s.Apellidos + "").ThenBy(s => s.Nombres).ThenBy(s => s.Id)
            : OrdenarPorNombre(consulta);
        return await proyectar(ordenada.Skip(desplazamiento).Take(tamano)).ToListAsync(ct);
    }

    private async Task<(IQueryable<Cliente> Consulta, int Total)> PrepararBusquedaAsync(
        string? termino, EstadoCliente? estado, CancellationToken ct)
    {
        var literal = FiltrarLiteral(Set.AsNoTracking(), termino, estado);
        if (string.IsNullOrEmpty(termino) || termino.Contains('\0') || termino.EnumerateRunes().Take(3).Count() < 3)
            return (literal, await literal.CountAsync(ct));

        var frase = "\"" + termino.Replace("\"", "\"\"") + "\"";
        // SQLite recorre primero las coincidencias FTS y busca sus filas, sin materializar un IN de identificadores.
        var indexada = Set.FromSql($"""
            SELECT c.*
            FROM ClientesBusqueda
            CROSS JOIN ClientesBusquedaClaves AS claves ON claves.Fila = ClientesBusqueda.rowid
            CROSS JOIN Clientes AS c ON c.Id = claves.ClienteId
            WHERE ClientesBusqueda MATCH {frase}
            """).AsNoTracking();
        var consulta = FiltrarLiteral(indexada, termino, estado);
        var candidatos = await Contexto.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM ClientesBusqueda WHERE ClientesBusqueda MATCH {frase}
            """).SingleAsync(ct);

        // SQLCipher aplica el mismo plegado que LIKE a este subconjunto ASCII.
        // K y S conservan el filtro literal: FTS también los equipara con K y ſ.
        if (!estado.HasValue && termino.All(c => (char.IsAsciiLetterOrDigit(c) || c == ' ') && c is not ('k' or 's')))
            return (consulta, candidatos);
        if (candidatos == 0) return (consulta, 0);

        // Para consultas de texto muy densas, contar con LIKE evita buscar casi toda la tabla por GUID.
        var consultaConteo = candidatos >= UmbralConteoDenso && (long)candidatos * 4 >= await Set.CountAsync(ct)
            ? literal
            : consulta;
        return (consulta, await consultaConteo.CountAsync(ct));
    }

    private static IQueryable<Cliente> FiltrarLiteral(IQueryable<Cliente> query, string? termino, EstadoCliente? estado)
    {
        if (estado.HasValue)
            query = query.Where(s => s.Estado == estado.Value);
        if (string.IsNullOrEmpty(termino)) return query;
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
