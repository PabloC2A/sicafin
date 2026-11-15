using System.Reflection;
using System.Text.RegularExpressions;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.ViewModels;
using SICAFIN.Desktop;

namespace SICAFIN.Tests.Arquitectura;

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

    // Solo detecta texto formado a mano; un array de errores en una bitácora
    // estructurada no es un mensaje de UI ni debe convertirse en string.
    [GeneratedRegex(@"string\.Join\([^;\r\n]*\.Errores\.Select\(")]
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

    [Fact]
    public void FormulariosCriticos_UsanLayoutAdaptableYSinAnchosRigidos()
    {
        var vistas = new[]
        {
            Path.Combine(Desktop, "Views", "Inicio", "InicioView.axaml"),
            Path.Combine(Desktop, "Views", "Contabilidad", "BalanceView.axaml"),
            Path.Combine(Desktop, "Views", "Contabilidad", "AsientoManualView.axaml"),
            Path.Combine(Desktop, "Views", "Contabilidad", "PeriodoContableView.axaml"),
            Path.Combine(Desktop, "Views", "Contabilidad", "LibroDiarioView.axaml"),
            Path.Combine(Desktop, "Views", "Reportes", "ReportesView.axaml"),
            Path.Combine(Desktop, "Views", "Ventanilla", "CajaHistorialView.axaml"),
            Path.Combine(Desktop, "Views", "Socios", "SocioFichaView.axaml"),
            Path.Combine(Desktop, "Views", "Seguridad", "UsuariosView.axaml"),
            Path.Combine(Desktop, "Views", "Creditos", "CreditoFichaView.axaml")
        };

        foreach (var vista in vistas)
        {
            var xaml = ComentarioXaml().Replace(File.ReadAllText(vista), string.Empty);
            if (!vista.EndsWith("UsuariosView.axaml", StringComparison.Ordinal))
                Assert.Contains("<layout:AdaptiveFieldsGrid", xaml, StringComparison.Ordinal);
            Assert.DoesNotMatch(@"<(TextBox|ComboBox|CalendarDatePicker|DatePicker|NumericUpDown|MaskedTextBox|AutoCompleteBox|forms:DateField)[^>]*\sWidth=""\d+""", xaml);
        }
    }

    [Fact]
    public void EstadosDinamicos_ExponenRegionesVivasAccesibles()
    {
        var dialogs = File.ReadAllText(Path.Combine(Desktop, "Themes", "Dialogs.axaml"));
        var typography = File.ReadAllText(Path.Combine(Desktop, "Themes", "Typography.axaml"));
        var emptyState = File.ReadAllText(Path.Combine(Desktop, "Controls", "Primitives", "EmptyState.axaml"));
        var dialogShell = File.ReadAllText(Path.Combine(Desktop, "Controls", "Dialogs", "FormDialogShell.axaml"));
        var mainShell = File.ReadAllText(Path.Combine(Desktop, "Shell", "MainShellView.axaml"));

        Assert.Contains("AutomationProperties.LiveSetting\" Value=\"Assertive", dialogs, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting\" Value=\"Assertive", typography, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", emptyState, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", dialogShell, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.LiveSetting=\"Assertive\"", mainShell, StringComparison.Ordinal);
    }

    [Fact]
    public void Paleta_EsencialCumpleContrasteWcagAa()
    {
        var colors = File.ReadAllText(Path.Combine(Desktop, "Themes", "Colors.axaml"));
        var light = ThemeBlock(colors, "Light");
        var dark = ThemeBlock(colors, "Dark");

        AssertContrast(light, "TextPrimaryColor", "BackgroundColor");
        AssertContrast(light, "TextSecondaryColor", "BackgroundColor");
        AssertContrast(light, "ErrorColor", "ErrorSurfaceColor");
        AssertContrast(light, "PrimaryActionForegroundColor", "PrimaryActionColor");
        AssertContrast(light, "TextOnSecondaryColor", "SecondarySurfaceColor");
        AssertContrast(dark, "TextPrimaryColor", "BackgroundColor");
        AssertContrast(dark, "TextSecondaryColor", "BackgroundColor");
        AssertContrast(dark, "ErrorColor", "ErrorSurfaceColor");
        AssertContrast(dark, "PrimaryActionForegroundColor", "PrimaryActionColor");
        AssertContrast(dark, "TextOnSecondaryColor", "SecondaryColor");
    }

    private static string ThemeBlock(string xaml, string theme)
    {
        var match = Regex.Match(xaml, $@"<ResourceDictionary x:Key=""{theme}"">(?<body>.*?)</ResourceDictionary>", RegexOptions.Singleline);
        Assert.True(match.Success, $"No se encontró el tema {theme}.");
        return match.Groups["body"].Value;
    }

    private static void AssertContrast(string theme, string foregroundKey, string backgroundKey)
    {
        static string Color(string block, string key)
        {
            var match = Regex.Match(block, $@"<SolidColorBrush x:Key=""{key}"" Color=""(?<color>#[0-9A-Fa-f]{{6}})""");
            Assert.True(match.Success, $"No se encontró el color {key}.");
            return match.Groups["color"].Value;
        }

        static double Luminance(string hex)
        {
            static double Channel(int value)
            {
                var normalized = value / 255d;
                return normalized <= 0.04045 ? normalized / 12.92 : Math.Pow((normalized + 0.055) / 1.055, 2.4);
            }

            var red = Channel(Convert.ToInt32(hex.Substring(1, 2), 16));
            var green = Channel(Convert.ToInt32(hex.Substring(3, 2), 16));
            var blue = Channel(Convert.ToInt32(hex.Substring(5, 2), 16));
            return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
        }

        var foreground = Luminance(Color(theme, foregroundKey));
        var background = Luminance(Color(theme, backgroundKey));
        var ratio = (Math.Max(foreground, background) + 0.05) / (Math.Min(foreground, background) + 0.05);
        Assert.True(ratio >= 4.5, $"Contraste insuficiente entre {foregroundKey} y {backgroundKey}: {ratio:N2}:1.");
    }

    [Fact]
    public void EncabezadoDePagina_ExponeTituloYAccionesConSemanticaAccesible()
    {
        var header = File.ReadAllText(Path.Combine(Desktop, "Controls", "Layout", "PageHeader.axaml"));
        var breadcrumb = File.ReadAllText(Path.Combine(Desktop, "Controls", "Layout", "PageHeader.Breadcrumb.cs"));

        Assert.Contains("AutomationProperties.HeadingLevel=\"1\"", header, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"Acciones de la página\"", header, StringComparison.Ordinal);
        Assert.Contains("ToolTip.SetTip(boton, \"Ir a \" + partes[i])", breadcrumb, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Inicio", "Inicio")]
    [InlineData("Socios", "MenuSocios")]
    [InlineData("Créditos", "MenuPrestamos")]
    [InlineData("Captaciones", "MenuAhorros")]
    [InlineData("Caja", "Caja")]
    [InlineData("Contabilidad", "Contabilidad")]
    [InlineData("Administración", "Administracion")]
    public void Breadcrumb_ResuelveNivelesAnterioresEnTodoElSistema(string nivel, string ruta)
    {
        Assert.Equal(ruta, PageHeader.ResolverRutaPredeterminada(nivel));
    }

    [Fact]
    public void Breadcrumb_NoConvierteUnNivelDesconocidoEnEnlace()
    {
        Assert.Null(PageHeader.ResolverRutaPredeterminada("Pantalla actual"));
    }

    [Fact]
    public void Xaml_UsaPuntosSuspensivosTipograficos()
    {
        var inconsistencias = Buscar("*.axaml", new Regex(@"\.\.\.", RegexOptions.CultureInvariant));
        Assert.Empty(inconsistencias);
    }
}
