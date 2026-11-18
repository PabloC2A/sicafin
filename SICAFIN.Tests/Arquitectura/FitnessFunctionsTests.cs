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
    [Fact]
    public void T_ARCH_1_ViewModels_NoReferencian_AppServicios()
    {
        string raiz = RepoRoot.Encontrar();
        string carpeta = Path.Combine(raiz, "SICAFIN.Desktop", "ViewModels");
        var archivos = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories);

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
        var archivos = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories);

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
        var archivos = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories);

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
        var conBuild = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories)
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

        var violaciones = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories)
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

        var violaciones = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories)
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
}
