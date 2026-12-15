using System.Reflection;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Descubre por reflexión los ViewModels que implementan <see cref="IPantalla"/> y los construye
/// inyectando <see cref="CanalServicio"/>.
///</summary>
public sealed class CatalogoPantallas
{
    private readonly IReadOnlyList<IPantalla> _pantallas;

    /// <summary>Construye un catálogo explícito a partir de las pantallas suministradas.</summary>
    public CatalogoPantallas(IEnumerable<IPantalla> pantallas)
    {
        ArgumentNullException.ThrowIfNull(pantallas);
        _pantallas = pantallas
            .OrderBy(p => p.Modulo, StringComparer.Ordinal)
            .ThenBy(p => p.Titulo, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Construye el catálogo descubriendo pantallas del escritorio y ensamblados adicionales.</summary>
    public CatalogoPantallas(CanalServicio canal, params Assembly[] ensambladosAdicionales)
    {
        ArgumentNullException.ThrowIfNull(canal);
        ArgumentNullException.ThrowIfNull(ensambladosAdicionales);

        var ensamblados = new[] { typeof(CatalogoPantallas).Assembly }
            .Concat(ensambladosAdicionales)
            .Distinct();

        var descubiertas = new List<IPantalla>();
        foreach (var tipo in ensamblados.SelectMany(ObtenerTiposCargables)
                     .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IPantalla).IsAssignableFrom(t)))
        {
            var ctorConCanal = tipo.GetConstructor([typeof(CanalServicio)]);
            if (ctorConCanal is null && tipo.GetConstructor(Type.EmptyTypes) is null)
            {
                continue;
            }

            var instancia = ctorConCanal is not null
                ? ctorConCanal.Invoke([canal])
                : Activator.CreateInstance(tipo);

            if (instancia is IPantalla pantalla)
            {
                descubiertas.Add(pantalla);
            }
        }

        _pantallas = descubiertas
            .OrderBy(p => p.Modulo, StringComparer.Ordinal)
            .ThenBy(p => p.Titulo, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Pantallas disponibles descubiertas en el catálogo.</summary>
    public IReadOnlyList<IPantalla> Pantallas => _pantallas;

    private static IEnumerable<Type> ObtenerTiposCargables(Assembly ensamblado)
    {
        try
        {
            return ensamblado.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }
}
