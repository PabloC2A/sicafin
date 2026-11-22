using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class VencimientosCreditoInicioConsulta(SicafinDbContext db) : IVencimientosCreditoInicioConsulta
{
    public async Task<VencimientosCreditoInicioDto> ObtenerAsync(
        DateOnly desde, DateOnly hasta, AgenciaInicioDto? agencia, CancellationToken ct)
    {
        var creditos = db.Creditos.AsNoTracking().Where(c => c.Estado == EstadoCredito.Activo);
        if (agencia is not null) creditos = creditos.Where(c => c.SucursalId == agencia.Id);

        var resultado = await creditos
            .SelectMany(c => c.Cuotas, (c, q) => new
            {
                CreditoId = c.Id, q.Vencimiento, q.Estado,
                Saldo = q.Capital + q.Interes - q.CapitalPagado - q.InteresPagado
            })
            .Where(q => q.Vencimiento >= desde && q.Vencimiento <= hasta
                        && q.Estado == EstadoCuota.Pendiente && q.Saldo > 0m)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Cuotas = g.Count(), Creditos = g.Select(q => q.CreditoId).Distinct().Count(),
                Monto = g.Sum(q => q.Saldo)
            }).SingleOrDefaultAsync(ct);

        return new VencimientosCreditoInicioDto(desde, hasta, resultado?.Cuotas ?? 0,
            resultado?.Creditos ?? 0, resultado?.Monto ?? 0m, agencia?.Nombre);
    }
}
