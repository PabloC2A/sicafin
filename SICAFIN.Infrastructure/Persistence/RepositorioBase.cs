using Microsoft.EntityFrameworkCore;

namespace SICAFIN.Infrastructure.Persistence;

/// <summary>
/// Base de repositorios: DbSet tipado + Agregar/Actualizar comunes.
/// Las consultas quedan en cada repositorio (cada agregado incluye lo suyo).
/// </summary>
internal abstract class RepositorioBase<T> where T : class
{
    protected RepositorioBase(SicafinDbContext contexto) => Contexto = contexto;

    protected SicafinDbContext Contexto { get; }

    protected DbSet<T> Set => Contexto.Set<T>();

    public Task AgregarAsync(T entidad, CancellationToken ct = default)
    {
        Set.Add(entidad);
        return Task.CompletedTask;
    }

    public void Actualizar(T entidad) => Set.Update(entidad);
}
