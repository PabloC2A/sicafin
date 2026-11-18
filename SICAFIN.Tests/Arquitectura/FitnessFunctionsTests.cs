using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System;
using NetArchTest.Rules;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop;
using SICAFIN.Domain.Clientes;
using Xunit;

namespace SICAFIN.Tests.Arquitectura;

/// <summary>
/// Fitness Functions (Gate F8): reglas arquitectónicas continuas de
/// Composition Root único, anti-Service Locator y fronteras de capas.
/// </summary>
public sealed class FitnessFunctionsTests
{
    private static string[] FuentesDe(string carpeta) =>
        Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToArray();

    [Fact]
    public void T_ARCH_1_ViewModels_NoReferencian_AppServicios()
    {
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop", "ViewModels");
        var archivos = FuentesDe(carpeta);

        var conLocator = archivos
            .Where(f => File.ReadAllText(f).Contains("App.Servicios", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.Empty(conLocator);
    }

    [Fact]
    public void T_ARCH_1_Shell_NoReferencia_AppServicios()
    {
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop", "Shell");
        var archivos = FuentesDe(carpeta);

        var conLocator = archivos
            .Where(f => File.ReadAllText(f).Contains("App.Servicios", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.Empty(conLocator);
    }

    [Fact]
    public void T_ARCH_1_ViewModels_NoUsan_GetServiceNiGetRequiredService()
    {
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop", "ViewModels");
        var archivos = FuentesDe(carpeta);

        var conLocator = archivos
            .Where(f =>
            {
                string t = File.ReadAllText(f);
                return t.Contains("GetRequiredService<", StringComparison.Ordinal)
                    || t.Contains(".GetService<", StringComparison.Ordinal);
            })
            .Select(Path.GetFileName)
            .ToList();

        Assert.Empty(conLocator);
    }

    [Fact]
    public void T_ARCH_2_UnicoBuildServiceProvider_EstaEnDependencyInjectionConfigurator()
    {
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop");
        var conBuild = FuentesDe(carpeta)
            .Where(f =>
            {
                string t = File.ReadAllText(f);
                return t.Contains("BuildServiceProvider", StringComparison.Ordinal)
                    || t.Contains("new ServiceCollection", StringComparison.Ordinal);
            })
            .Select(f => Path.GetRelativePath(raiz, f).Replace('\\', '/'))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            ["SICAFIN.Desktop/Bootstrap/DependencyInjectionConfigurator.cs"],
            conBuild);
    }

    [Fact]
    public void T_ARCH_4_IServiceProvider_SoloEnTiposPermitidos()
    {
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop");
        string[] permitidos =
        [
            "App.axaml.cs",
            "Program.cs",
            "Bootstrap/DependencyInjectionConfigurator.cs",
            "Bootstrap/Bootstrapper.cs",
            "Bootstrap/BootstrapResult.cs",
            "Bootstrap/IViewModelFactory.cs",
            "Navigation/Services/RootNavigator.cs",
        ];

        var violaciones = FuentesDe(carpeta)
            .Where(f =>
            {
                string rel = Path.GetRelativePath(carpeta, f).Replace('\\', '/');
                if (permitidos.Contains(rel, StringComparer.Ordinal))
                {
                    return false;
                }

                string t = File.ReadAllText(f);
                return t.Contains("IServiceProvider", StringComparison.Ordinal)
                    || t.Contains("GetRequiredService<", StringComparison.Ordinal)
                    || t.Contains(".GetService<", StringComparison.Ordinal);
            })
            .Select(f => Path.GetRelativePath(carpeta, f).Replace('\\', '/'))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(violaciones);
    }

    [Fact]
    public void T_ARCH_5_Ocupado_SoloSeAsignaEnViewModelBase()
    {
        // El try/catch/finally del busy-state vive en ViewModelBase.EjecutarOperacionAsync;
        // ningún ViewModel/Shell/Navigation vuelve a asignar Ocupado a mano.
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop");

        var violaciones = FuentesDe(carpeta)
            .Where(f =>
            {
                string rel = Path.GetRelativePath(carpeta, f).Replace('\\', '/');
                if (rel.Equals("Presentation/Lifecycle/ViewModelBase.cs", StringComparison.Ordinal))
                {
                    return false;
                }

                string t = File.ReadAllText(f);
                return Regex.IsMatch(t, @"\bOcupado\s*=\s*(true|false)");
            })
            .Select(f => Path.GetRelativePath(carpeta, f).Replace('\\', '/'))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        Assert.Empty(violaciones);
    }

    [Fact]
    public void Dominio_NoDebeDependerDe_OtrasCapas()
    {
        NetArchTest.Rules.TestResult resultado = Types.InAssembly(typeof(Cliente).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("SICAFIN.Application", "SICAFIN.Infrastructure", "SICAFIN.Desktop")
            .GetResult();

        Assert.True(resultado.IsSuccessful,
            string.Join(Environment.NewLine, resultado.FailingTypeNames ?? []));
    }

    [Fact]
    public void Aplicacion_NoDebeDependerDe_InfraestructuraNiDesktop()
    {
        NetArchTest.Rules.TestResult resultado = Types.InAssembly(typeof(AutenticarUsuario).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("SICAFIN.Infrastructure", "SICAFIN.Desktop")
            .GetResult();

        Assert.True(resultado.IsSuccessful,
            string.Join(Environment.NewLine, resultado.FailingTypeNames ?? []));
    }

    [Fact]
    public void Infraestructura_NoDebeDependerDe_Desktop()
    {
        NetArchTest.Rules.TestResult resultado = Types.InAssembly(typeof(SICAFIN.Infrastructure.Persistence.SicafinDbContext).Assembly)
            .ShouldNot()
            .HaveDependencyOn("SICAFIN.Desktop")
            .GetResult();

        Assert.True(resultado.IsSuccessful,
            string.Join(Environment.NewLine, resultado.FailingTypeNames ?? []));
    }

    [Fact]
    public void ComandosYConsultas_DebenSer_SealedRecords()
    {
        NetArchTest.Rules.TestResult resultado = Types.InAssembly(typeof(AutenticarUsuario).Assembly)
            .That()
            .ImplementInterface(typeof(MediatR.IRequest<>))
            .And()
            .AreClasses()
            .Should()
            .BeSealed()
            .GetResult();

        Assert.True(resultado.IsSuccessful,
            string.Join(Environment.NewLine, resultado.FailingTypeNames ?? []));

        var noRecords = typeof(AutenticarUsuario).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && (typeof(MediatR.IRequest).IsAssignableFrom(t)
                            || t.GetInterfaces().Any(i => i.IsGenericType
                                                          && i.GetGenericTypeDefinition() == typeof(MediatR.IRequest<>))))
            .Where(t => !t.IsSealed
                        || t.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is null
                        || !typeof(IEquatable<>).MakeGenericType(t).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(noRecords.Count == 0,
            $"Comandos o consultas que no son sealed record: {string.Join(Environment.NewLine, noRecords)}");
    }

    [Fact]
    public void App_NoEsServiceLocator_PublicoEnSoloPuenteNullable()
    {
        // App.Servicios debe existir como puente nullable (bridge temporal P0),
        // sin alias ServiceProvider (ya eliminado en F8).
        var prop = typeof(App).GetProperty(
            "ServiceProvider",
            BindingFlags.Public | BindingFlags.Static);

        Assert.Null(prop);

        var servicios = typeof(App).GetProperty(
            "Servicios",
            BindingFlags.Public | BindingFlags.Static);

        Assert.NotNull(servicios);
        Assert.Equal(
            typeof(IServiceProvider),
            Nullable.GetUnderlyingType(servicios.PropertyType) ?? servicios.PropertyType);
    }

    [Fact]
    public void LogicaPresentacion_NoUsaDispatcherNiApplicationDirecto()
    {
        string raiz = RepoRoot.Encontrar();
        string[] carpetas = ["ViewModels", "Shell", "Navigation", "Services"];
        var prohibido = new Regex(@"\bDispatcher\.UIThread\b|\bnew\s+DispatcherTimer\b|Avalonia\.Application\.Current");

        var violaciones = carpetas
            .SelectMany(c => FuentesDe(Path.Combine(raiz, "SICAFIN.Desktop", c)))
            .Where(f => !f.EndsWith(".axaml.cs", StringComparison.OrdinalIgnoreCase)
                        && Path.GetFileName(f) != "ExportadorReportes.cs")
            .Where(f => prohibido.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(raiz, f))
            .ToList();

        Assert.True(violaciones.Count == 0,
            $"Usos directos de Dispatcher/Application fuera de vistas/AdaptadorUiAvalonia: {string.Join(", ", violaciones)}");
    }
}
