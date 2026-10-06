using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Infrastructure.Auditoria;

internal sealed class AuditoriaRepositorio(SicafinDbContext context) : RepositorioBase<AuditoriaComando>(context), IAuditoriaRepositorio
{

    public async Task<(IReadOnlyList<ActividadSocioRegistro> Items, int Total)> ListarSocioAsync(Guid socioId, DateTime? desde, DateTime? hasta, int pagina, int? tamanoPagina = 10, CancellationToken ct = default)
    {
        var ids = new List<string> { socioId.ToString() };
        ids.AddRange(await Contexto.Creditos.Where(c=>c.ClienteId==socioId).Select(c=>c.Id.ToString()).ToListAsync(ct));
        ids.AddRange(await Contexto.CuentasAhorro.Where(c=>c.ClienteId==socioId).Select(c=>c.Id.ToString()).ToListAsync(ct));
        ids.AddRange(await Contexto.CuentasAporte.Where(c=>c.ClienteId==socioId).Select(c=>c.Id.ToString()).ToListAsync(ct));
        var tokens = ids.Select(id=>"\""+id+"\"").ToArray();
        var auditoria = Set.AsNoTracking().Where(a=>a.Trama!=null && tokens.Any(id=>a.Trama.Contains(id)))
            .Select(a=>new { Fecha=a.CreadoEn, Accion=a.Accion, Usuario=a.UsuarioId, Resultado=a.Exitoso ? "Completado" : "Fallido", Detalle="" });
        var estados = Contexto.Clientes.AsNoTracking().Where(c=>c.Id==socioId).SelectMany(c=>c.HistorialEstados)
            .Select(h=>new { Fecha=h.FechaCambio, Accion="Cambio de estado", Usuario=h.UsuarioId, Resultado="Completado", Detalle=h.Motivo ?? "Cambio de estado del socio" });
        var consulta = auditoria.Concat(estados);
        if (desde.HasValue) consulta=consulta.Where(a=>a.Fecha>=desde.Value);
        if (hasta.HasValue) consulta=consulta.Where(a=>a.Fecha<hasta.Value);
        var total = await consulta.CountAsync(ct);
        var ordenada = consulta.OrderByDescending(a=>a.Fecha).ThenBy(a=>a.Accion).AsQueryable();
        if (tamanoPagina is { } tamano) ordenada = ordenada.Skip((pagina-1)*tamano).Take(tamano);
        var filas = await ordenada.ToListAsync(ct);
        return (filas.Select(a=>new ActividadSocioRegistro(a.Fecha,a.Accion,a.Usuario,a.Resultado,a.Detalle)).ToArray(),total);
    }

    public async Task<IReadOnlyList<AuditoriaComando>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        return await Set.AsNoTracking()
            .Where(a => a.FechaOperativa >= desde && a.FechaOperativa <= hasta)
            .OrderBy(a => a.FechaOperativa)
            .ThenBy(a => a.CreadoEn)
            .ToListAsync(ct);
    }
}
