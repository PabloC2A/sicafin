using System.Reflection;
using System.Runtime.Versioning;

namespace SICAFIN.Pruebas.Humo;

/// <summary>Comprobación común de las pruebas de humo: el ensamblado carga y apunta a .NET 10.</summary>
internal static class Ensamblados
{
    public static Assembly CargarYVerificar(string nombre)
    {
        var ensamblado = Assembly.Load(new AssemblyName(nombre));

        Assert.Equal(nombre, ensamblado.GetName().Name);
        var marco = ensamblado.GetCustomAttribute<TargetFrameworkAttribute>();
        Assert.NotNull(marco);
        Assert.Equal(".NETCoreApp,Version=v10.0", marco.FrameworkName);
        return ensamblado;
    }
}
