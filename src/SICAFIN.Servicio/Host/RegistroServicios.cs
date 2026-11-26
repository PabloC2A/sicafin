using System.Reflection;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Descubrimiento y registro automático de módulos <see cref="IModuloServicio"/> en el host gRPC
/// (U-01 CA-11).
/// </summary>
public static class RegistroServicios
{
    /// <summary>
    /// Registra <see cref="ModuloComun"/> y todos los <see cref="IModuloServicio"/> concretos del
    /// ensamblado del servicio y de <paramref name="ensambladosAdicionales"/>.
    /// </summary>
    public static IReadOnlyList<IModuloServicio> Registrar(
        IServiceCollection servicios,
        IConfiguration configuracion,
        params Assembly[] ensambladosAdicionales)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(ensambladosAdicionales);

        var modulos = new List<IModuloServicio> { new ModuloComun() };
        var ensamblados = new[] { typeof(RegistroServicios).Assembly }
            .Concat(ensambladosAdicionales)
            .Distinct();

        var tiposModulo = ensamblados
            .SelectMany(ObtenerTiposCargables)
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                        && typeof(IModuloServicio).IsAssignableFrom(t)
                        && t != typeof(ModuloComun))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);

        foreach (var tipo in tiposModulo)
        {
            if (Activator.CreateInstance(tipo) is IModuloServicio modulo)
            {
                modulos.Add(modulo);
            }
        }

        foreach (var modulo in modulos)
        {
            modulo.RegistrarServicios(servicios, configuracion);
        }

        return modulos;
    }

    /// <summary>Mapea todos los endpoints gRPC de los módulos registrados.</summary>
    public static void Mapear(IEndpointRouteBuilder endpoints, IReadOnlyList<IModuloServicio> modulos)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(modulos);

        foreach (var modulo in modulos)
        {
            modulo.MapearEndpoints(endpoints);
        }
    }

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
