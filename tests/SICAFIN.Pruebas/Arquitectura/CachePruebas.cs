using System.Reflection;
using System.Text.RegularExpressions;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Arquitectura;

[Trait("Categoria", "Arquitectura")]
[Trait("Historia", "U-01")]
public sealed partial class CachePruebas
{
    private static readonly string[] PrefijosPermitidos =
    [
        "Parametro", "PlanCuenta", "Feriado", "DivisionTerritorial",
    ];

    [Fact]
    [Trait("Criterio", "U-01/CA-15")]
    public void AplicacionYDatos_NoUsanMemoryCacheNiDiccionariosEstaticosProhibidos()
    {
        var carpetas = new[]
        {
            RutasRepositorio.Ruta("src", "SICAFIN.Aplicacion"),
            RutasRepositorio.Ruta("src", "SICAFIN.Infraestructura.Datos"),
        };

        var archivos = carpetas
            .SelectMany(c => Directory.EnumerateFiles(c, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(s => s is "bin" or "obj"))
            .ToArray();

        var mencionesProhibidas = archivos
            .Where(f => MencionCacheMemoria().IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(RutasRepositorio.Raiz, f))
            .ToArray();

        Assert.True(mencionesProhibidas.Length == 0,
            "Uso prohibido de IMemoryCache/MemoryCache fuera de la política de caché: " + string.Join(", ", mencionesProhibidas));

        var ensamblados = new[] { typeof(IUnidadDeTrabajo).Assembly, typeof(UnidadDeTrabajo).Assembly };
        var camposProhibidos = new List<string>();
        foreach (var tipo in ensamblados.SelectMany(a => a.GetTypes()))
        {
            foreach (var campo in tipo.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!EsTipoDiccionarioOColeccionCache(campo.FieldType)
                    || campo.FieldType == typeof(System.Collections.Concurrent.ConcurrentDictionary<Type, PropertyInfo[]>))
                {
                    continue;
                }

                var permitido = PrefijosPermitidos.Any(p => tipo.Name.Contains(p, StringComparison.OrdinalIgnoreCase));
                if (!permitido)
                {
                    camposProhibidos.Add($"{tipo.FullName}.{campo.Name}");
                    continue;
                }

                var tieneInvalidacion = tipo.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .Any(m => m.Name.Contains("Invalidar", StringComparison.OrdinalIgnoreCase));
                if (!tieneInvalidacion)
                {
                    camposProhibidos.Add($"{tipo.FullName} (sin invalidación)");
                }
            }
        }

        Assert.True(camposProhibidos.Count == 0,
            "Campos estáticos de caché fuera de la lista permitida: " + string.Join(", ", camposProhibidos));
    }

    private static bool EsTipoDiccionarioOColeccionCache(Type tipo)
    {
        if (tipo.IsGenericType)
        {
            var def = tipo.GetGenericTypeDefinition();
            if (def == typeof(Dictionary<,>) || def == typeof(System.Collections.Concurrent.ConcurrentDictionary<,>))
            {
                return true;
            }
        }

        return tipo.Name.Contains("MemoryCache", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\b(IMemoryCache|MemoryCache)\b")]
    private static partial Regex MencionCacheMemoria();
}
