using Avalonia.Controls;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Humo de XAML: cada vista y control del Desktop se instancia (carga su XAML
/// compilado, bindings compilados y recursos) sin lanzar excepciones.
/// </summary>
public sealed class VistasXamlSmokeTests
{
    public static TheoryData<Type> Vistas()
    {
        var datos = new TheoryData<Type>();
        foreach (var tipo in typeof(ViewModelBase).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true }
                                 && typeof(UserControl).IsAssignableFrom(t)
                                 && t.GetConstructor(Type.EmptyTypes) is not null)
                     .OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            datos.Add(tipo);
        }

        return datos;
    }

    [Theory]
    [MemberData(nameof(Vistas))]
    public void Vista_SeInstanciaSinErrores(Type vista)
    {
        Exception? error = null;

        HeadlessAvalonia.Ejecutar(() => error = Record.Exception(() => Activator.CreateInstance(vista)));

        Assert.Null(error);
    }
}
