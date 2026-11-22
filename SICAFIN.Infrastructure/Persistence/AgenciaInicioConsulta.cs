using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Inicio;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class AgenciaInicioConsulta(SicafinDbContext db) : IAgenciaInicioConsulta
{
    public async Task<AgenciaInicioDto?> BuscarDelUsuarioAsync(string codigo, CancellationToken ct)
    {
        var asignaciones = await (
            from usuario in db.Usuarios.AsNoTracking()
            where EF.Functions.Collate(usuario.Codigo, "NOCASE") == codigo && usuario.Activo && !usuario.Bloqueado
            join personal in db.Personal.AsNoTracking() on (Guid?)usuario.Id equals personal.UsuarioId
            where personal.Activo
            join sucursal in db.Sucursales.AsNoTracking() on personal.SucursalId equals sucursal.Id
            where sucursal.Activa
            select new AgenciaInicioDto(sucursal.Id, sucursal.Nombre))
            .Distinct().Take(2).ToArrayAsync(ct);

        return asignaciones.Length == 1 ? asignaciones[0] : null;
    }
}
