using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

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

    public void Actualizar(T entidad)
    {
        // Los hijos agregados por el dominio nacen con Id no-default (V7):
        // si los descubre DetectChanges los marca Modified (asume que existen)
        // y el UPDATE no encuentra su fila. Se marcan Added explícitamente,
        // con autodetección pausada (Entries()/Entry() la dispararían y los
        // quemaría como Modified antes de poder marcarlos).
        var rastreador = contexto.ChangeTracker;
        var autoDetect = rastreador.AutoDetectChangesEnabled;
        rastreador.AutoDetectChangesEnabled = false;
        try
        {
            MarcarHijosNuevosComoAdded(entidad);

            var entrada = contexto.Entry(entidad);
            if (entrada.State != EntityState.Detached)
            {
                return;
            }

            contexto.Attach(entidad);
            entrada.State = EntityState.Modified;
        }
        finally
        {
            rastreador.AutoDetectChangesEnabled = autoDetect;
        }
    }

    private void MarcarHijosNuevosComoAdded(object raiz)
    {
        // Sin autodetección: Entries() devuelve solo lo ya rastreado.
        var rastreadas = new HashSet<object>(
            contexto.ChangeTracker.Entries().Select(e => e.Entity),
            ReferenceEqualityComparer.Instance);
        var visitados = new HashSet<object>(ReferenceEqualityComparer.Instance) { raiz };
        var pendientes = new Stack<object>();
        pendientes.Push(raiz);

        while (pendientes.Count > 0)
        {
            var actual = pendientes.Pop();
            var tipo = contexto.Model.FindEntityType(actual.GetType());
            // Los owned los resuelve EF junto a su dueño: no tocarlos.
            if (tipo is null || tipo.IsOwned())
            {
                continue;
            }

            foreach (var navegacion in tipo.GetNavigations())
            {
                // GetGetter() cubre navegaciones por campo (estilo DDD:
                // IReadOnlyList => _campo.AsReadOnly(), sin setter).
                object? valor;
                try
                {
                    valor = navegacion.GetGetter().GetClrValue(actual);
                }
                catch
                {
                    continue;
                }

                if (valor is null)
                {
                    continue;
                }

                if (valor is IEnumerable coleccion && valor is not string)
                {
                    foreach (var item in coleccion)
                    {
                        if (item is not null && visitados.Add(item))
                        {
                            pendientes.Push(item);
                        }
                    }
                }
                else if (visitados.Add(valor))
                {
                    pendientes.Push(valor);
                }
            }

            // Entry().State atómico (sin cascada al grafo): lo no rastreado
            // alcanzable desde la raíz es un hijo agregado por el dominio.
            // Entry() sobre lo ya rastreado es no-op, así que lo existente
            // conserva su estado.
            if (!ReferenceEquals(actual, raiz) && !rastreadas.Contains(actual))
            {
                contexto.Entry(actual).State = EntityState.Added;
                rastreadas.Add(actual);
            }
        }
    }
}
