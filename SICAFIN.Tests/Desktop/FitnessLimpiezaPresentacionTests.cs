using System.Reflection;
using System.Text.RegularExpressions;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.ViewModels;
using SICAFIN.Desktop;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Fitness functions de la limpieza de presentación: bindings compilados, rutas
/// tipadas, errores de negocio centralizados y una vista por cada ViewModel.
/// </summary>
public sealed partial class FitnessLimpiezaPresentacionTests
{
    private static string Desktop => Path.Combine(RepoRoot.Encontrar(), "SICAFIN.Desktop");

    private static IEnumerable<string> Archivos(string patron) =>
        Directory.GetFiles(Desktop, patron, SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static List<string> Buscar(string patronArchivo, Regex patron) =>
        Archivos(patronArchivo)
            .SelectMany(f => File.ReadAllLines(f).Select((l, i) => (Archivo: Path.GetFileName(f), Linea: i + 1, Texto: l)))
            .Where(x => patron.IsMatch(x.Texto))
            .Select(x => $"{x.Archivo}:{x.Linea}: {x.Texto.Trim()}")
            .ToList();

    [GeneratedRegex(@"x:CompileBindings=""False""")]
    private static partial Regex BindingsReflexivos();

    [GeneratedRegex(@"\b(SolicitarNavegacion|NavegarA)\(""")]
    private static partial Regex RutaLiteral();

    [GeneratedRegex(@"Errores\.Select\(e => e\.Mensaje\)")]
    private static partial Regex UnionManualDeErrores();

    [GeneratedRegex(@"public \w+\(\) : this\(\s*null!")]
    private static partial Regex ConstructorDeDisenador();

    [GeneratedRegex(@"""#[0-9A-Fa-f]{3,8}""")]
    private static partial Regex ColorHexLiteral();

    [GeneratedRegex(@"FontSize=""[0-9]")]
    private static partial Regex FontSizeLiteral();

    [Fact]
    public void Xaml_ColoresSaleDelTemaYNoDeHexLiterales()
    {
        var fueraDelTema = Buscar("*.axaml", ColorHexLiteral())
            .Where(l => !l.StartsWith("Colors.axaml", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(fueraDelTema);
    }

    [Fact]
    public void Xaml_UsaBindingsCompilados()
    {
        Assert.Empty(Buscar("*.axaml", BindingsReflexivos()));
    }

    [Fact]
    public void Navegacion_UsaLasConstantesDeRutas()
    {
        Assert.Empty(Buscar("*.cs", RutaLiteral()));
    }

    [Fact]
    public void ErroresDeNegocio_SeMuestranConElHelperCentral()
    {
        var fueraDelHelper = Buscar("*.cs", UnionManualDeErrores())
            .Where(l => !l.StartsWith("MensajesError.cs", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(fueraDelHelper);
    }

    [Fact]
    public void ViewModels_NoTienenConstructoresDeDisenadorConDependenciasNulas()
    {
        Assert.Empty(Buscar("*.cs", ConstructorDeDisenador()));
    }

    [Fact]
    public void Xaml_FontSizeSaleDelTemaYNoDeLiterales()
    {
        var literales = Archivos("*.axaml")
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Themes{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadAllLines(f).Select((l, i) => (Archivo: Path.GetFileName(f), Linea: i + 1, Texto: l)))
            .Where(x => FontSizeLiteral().IsMatch(x.Texto))
            .Select(x => $"{x.Archivo}:{x.Linea}: {x.Texto.Trim()}")
            .ToList();

        Assert.Empty(literales);
    }

    [Fact]
    public void CadaViewModelNavegable_TieneSuVista()
    {
        var sinVista = typeof(ViewModelBase).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && (typeof(ViewModelBase).IsAssignableFrom(t) || typeof(ObservableViewModel).IsAssignableFrom(t))
                        && t.GetCustomAttribute<System.Runtime.CompilerServices.CompilerGeneratedAttribute>() is null)
            .Where(t => t.Name != "SidebarViewModel") // lo consume el control Sidebar, no el ViewLocator
            .Where(t => ViewLocator.TipoDeVista(t) is null)
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(sinVista);
    }

    [Fact]
    public void Rutas_SonUnicasYCoincidenConSuNombre()
    {
        var campos = typeof(Rutas).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .ToList();

        Assert.NotEmpty(campos);
        Assert.All(campos, f => Assert.Equal(f.Name, f.GetRawConstantValue()));
    }

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex ComentarioXaml();

    [GeneratedRegex(@"<(Button|TextBox|ComboBox|CalendarDatePicker|DatePicker|NumericUpDown|MaskedTextBox|AutoCompleteBox)(?=[\s/>])[^>]*>", RegexOptions.Singleline)]
    private static partial Regex ControlInteractivo();

    [Fact]
    public void Xaml_ControlesInteracivos_TienenNombreAccesible()
    {
        var sinNombre = new List<string>();
        foreach (var archivo in Archivos("*.axaml"))
        {
            var texto = ComentarioXaml().Replace(File.ReadAllText(archivo), string.Empty);
            foreach (Match m in ControlInteractivo().Matches(texto))
            {
                if (!m.Value.Contains("AutomationProperties.Name", StringComparison.Ordinal))
                {
                    var linea = texto[..m.Index].Count(c => c == '\n') + 1;
                    sinNombre.Add($"{Path.GetFileName(archivo)}:{linea}: {m.Value.Split('\n')[0].Trim()}");
                }
            }
        }

        Assert.Empty(sinNombre);
    }
}
