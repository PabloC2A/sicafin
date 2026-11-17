using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ResumenInicioConsulta(SicafinDbContext db) : IResumenInicioConsulta
{
    public async Task<ResumenInicioDto> ObtenerAsync(DateOnly hoy, CancellationToken ct)
    {
        // Una misma foto para todos los indicadores; solo columnas necesarias, sin rastrear agregados.
        await using var foto = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;
        var ahorros = await CuentasActivas().Select(c => c.Saldo).ToListAsync(ct);
        var creditos = await db.Creditos.AsNoTracking()
            .Select(c => new { c.Id, c.Estado, c.ProductoCreditoId }).ToListAsync(ct);
        var cuotas = await db.Creditos.AsNoTracking()
            .Where(c => c.Estado == EstadoCredito.Activo || c.Estado == EstadoCredito.Pagado)
            .SelectMany(c => c.Cuotas, (c, q) => new
            {
                CreditoId = c.Id, q.Capital, q.CapitalPagado, q.Interes, q.InteresPagado, q.Vencimiento
            }).ToListAsync(ct);
        var productos = await db.ProductosCredito.AsNoTracking()
            .Select(p => new { p.Id, p.Nombre }).ToDictionaryAsync(p => p.Id, p => p.Nombre, ct);
        var desembolsos = await db.Creditos.AsNoTracking()
            .SelectMany(c => c.Transacciones)
            .Where(t => t.Tipo == TipoTransaccionCredito.Desembolso && t.Fecha <= hoy)
            .Select(t => new { t.Fecha, t.Monto }).ToListAsync(ct);
        var porCredito = cuotas.GroupBy(q => q.CreditoId).ToDictionary(g => g.Key, g => new
        {
            Pendiente = g.Sum(q => q.Capital - q.CapitalPagado),
            EnMora = g.Any(q => q.Vencimiento < hoy && q.Capital + q.Interes - q.CapitalPagado - q.InteresPagado > 0)
        });
        var activos = creditos.Where(c => c.Estado == EstadoCredito.Activo).ToArray();
        var resultado = new ResumenInicioDto(hoy, ahorros.Sum(), ahorros.Count,
            activos.Sum(c => porCredito.TryGetValue(c.Id, out var q) ? q.Pendiente : 0),
            cuotas.Sum(q => q.CapitalPagado),
            creditos.GroupBy(c => c.Estado).OrderBy(g => g.Key)
                .Select(g => new SegmentoInicioDto(g.Key.ToString(), g.Count(), 0)).ToArray(),
            activos.GroupBy(c => porCredito.TryGetValue(c.Id, out var q) && q.EnMora)
                .OrderBy(g => g.Key).Select(g => new SegmentoInicioDto(g.Key ? "Con atraso" : "Al día", g.Count(),
                    g.Sum(c => porCredito.TryGetValue(c.Id, out var q) ? q.Pendiente : 0))).ToArray(),
            activos.GroupBy(c => c.ProductoCreditoId)
                .Select(g => new SegmentoInicioDto(productos.GetValueOrDefault(g.Key, "Producto sin catálogo"), g.Count(),
                    g.Sum(c => porCredito.TryGetValue(c.Id, out var q) ? q.Pendiente : 0)))
                .OrderByDescending(g => g.Monto).ThenBy(g => g.Etiqueta).ToArray(),
            desembolsos.GroupBy(t => new { t.Fecha.Year, t.Fecha.Month }).OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .Select(g => new DesembolsoMesInicioDto(g.Key.Year, g.Key.Month, g.Sum(t => t.Monto))).ToArray());
        if (foto is not null) await foto.CommitAsync(ct);
        return resultado;
    }

    public async Task<IReadOnlyList<MayorAhorroInicioDto>> ListarMayoresAhorrosAsync(CancellationToken ct)
    {
        var cuentas = await CuentasActivas()
            .Join(db.Clientes, c => c.ClienteId, s => s.Id,
                (c, s) => new { c.ClienteId, c.Saldo, Nombre = s.Nombres + " " + s.Apellidos })
            .ToListAsync(ct);
        return cuentas.GroupBy(c => c.ClienteId)
            .Select(g => new { ClienteId = g.Key, Nombre = g.First().Nombre.Trim(), Saldo = g.Sum(c => c.Saldo) })
            .Where(s => s.Saldo > 0).OrderByDescending(s => s.Saldo).ThenBy(s => s.Nombre).ThenBy(s => s.ClienteId)
            .Take(5).Select(s => new MayorAhorroInicioDto(s.Nombre, s.Saldo)).ToArray();
    }

    private IQueryable<SICAFIN.Domain.Ahorros.CuentaAhorro> CuentasActivas()
        => db.CuentasAhorro.AsNoTracking().Where(c => c.Estado == EstadoCuentaAhorro.Activa);
}
