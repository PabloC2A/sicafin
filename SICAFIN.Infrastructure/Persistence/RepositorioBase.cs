using Microsoft.EntityFrameworkCore;

namespace SICAFIN.Infrastructure.Persistence;

/// <summary>
/// Base de repositorios: DbSet tipado + Agregar/Actualizar comunes.
/// Las consultas quedan en cada repositorio (cada agregado incluye lo suyo).
/// </summary>
internal abstract class RepositorioBase<T>(SicafinDbContext contexto) where T : class
{
    protected SicafinDbContext Contexto => contexto;

    protected DbSet<T> Set => contexto.Set<T>();

    public Task AgregarAsync(T entidad, CancellationToken ct = default)
    {
        Set.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(T entidad) => Set.Update(entidad);
}
