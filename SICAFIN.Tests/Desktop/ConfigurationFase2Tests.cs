using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using Xunit;

namespace SICAFIN.Tests.Desktop;

[Collection("BootstrapLifecycle")]
public sealed class ConfigurationFase2Tests
{
    [Fact]
    public void DeteccionEntorno_SintaxisSeparada_PrevaleceSobreVariablesEntorno()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?>
            {
                ["SICAFIN_ENVIRONMENT"] = "Staging",
                ["DOTNET_ENVIRONMENT"] = "Production",
            },
            () =>
            {
                string entorno = EnvironmentDetector.Detectar(["--environment", "Development"]);
                Assert.Equal("Development", entorno);
            });
    }

    [Fact]
    public void DeteccionEntorno_SintaxisIgual_PrevaleceSobreVariablesEntorno()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?>
            {
                ["SICAFIN_ENVIRONMENT"] = "Development",
                ["DOTNET_ENVIRONMENT"] = "Production",
            },
            () =>
            {
                string entorno = EnvironmentDetector.Detectar(["--environment=Staging"]);
                Assert.Equal("Staging", entorno);
            });
    }

    [Fact]
    public void DeteccionEntorno_OrdenCompletoPrecedencia_ValidaCadenaCompleta()
    {
        var originales = new Dictionary<string, string?>
        {
            ["SICAFIN_ENVIRONMENT"] = Environment.GetEnvironmentVariable("SICAFIN_ENVIRONMENT"),
            ["DOTNET_ENVIRONMENT"] = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"),
        };

        try
        {
            // CLI > SICAFIN_ENVIRONMENT > DOTNET_ENVIRONMENT > Production.
            Environment.SetEnvironmentVariable("SICAFIN_ENVIRONMENT", "Staging");
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
            Assert.Equal("Development", EnvironmentDetector.Detectar(["--environment", "Development"]));

            // Sin CLI: SICAFIN_ENVIRONMENT > DOTNET_ENVIRONMENT.
            Assert.Equal("Staging", EnvironmentDetector.Detectar([]));

            // Sin CLI ni SICAFIN: DOTNET_ENVIRONMENT.
            Environment.SetEnvironmentVariable("SICAFIN_ENVIRONMENT", null);
            Assert.Equal("Production", EnvironmentDetector.Detectar([]));

            // Sin ninguna fuente: Production fijo.
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", null);
            Assert.Equal("Production", EnvironmentDetector.Detectar([]));
        }
        finally
        {
            foreach (var (clave, valor) in originales)
            {
                Environment.SetEnvironmentVariable(clave, valor);
            }
        }
    }

    [Fact]
    public void DeteccionEntorno_ConValorInvalido_LanzaFatalBootstrapException()
    {
        Assert.Throws<FatalBootstrapException>(() => EnvironmentDetector.Detectar(["--environment", "Testing"]));
        Assert.Throws<FatalBootstrapException>(() => EnvironmentDetector.Detectar(["--environment"]));
        Assert.Throws<FatalBootstrapException>(() => EnvironmentDetector.Detectar(["--environment="]));
        Assert.Throws<FatalBootstrapException>(() => EnvironmentDetector.Detectar(["--environment", "--foo"]));
        Assert.Throws<FatalBootstrapException>(() => EnvironmentDetector.Detectar(["--environment", "dev"]));
    }

    [Fact]
    public void Precedencia_ArgumentoCliSobrescribeVariableEntornoYAppSettings()
    {
        string dir = CrearDirTemporal();
        try
        {
            File.WriteAllText(
                Path.Combine(dir, "appsettings.json"),
                "{ \"Application\": { \"Name\": \"JsonBase\" } }");

            ConVariablesEntorno(
                new Dictionary<string, string?> { ["SICAFIN_Application__Name"] = "ValorEnv" },
                () =>
                {
                    IConfigurationRoot config = ConfigurationLoader.Cargar(
                        "Production", ["--Application:Name=ValorCli"], dir);
                    try
                    {
                        Assert.Equal("ValorCli", config["Application:Name"]);
                    }
                    finally
                    {
                        (config as IDisposable)?.Dispose();
                    }
                });
        }
        finally
        {
            EliminarDirTemporal(dir);
        }
    }

    [Fact]
    public void Precedencia_VariableEntornoSobrescribeAppSettings()
    {
        string dir = CrearDirTemporal();
        try
        {
            File.WriteAllText(
                Path.Combine(dir, "appsettings.json"),
                "{ \"Application\": { \"Name\": \"JsonBase\" } }");

            ConVariablesEntorno(
                new Dictionary<string, string?> { ["SICAFIN_Application__Name"] = "ValorEnv" },
                () =>
                {
                    IConfigurationRoot config = ConfigurationLoader.Cargar("Production", [], dir);
                    try
                    {
                        Assert.Equal("ValorEnv", config["Application:Name"]);
                    }
                    finally
                    {
                        (config as IDisposable)?.Dispose();
                    }
                });
        }
        finally
        {
            EliminarDirTemporal(dir);
        }
    }

    [Fact]
    public void CargaConfiguracion_ConJsonCorrupto_LanzaFatalBootstrapExceptionConInnerException()
    {
        string dir = CrearDirTemporal();
        try
        {
            File.WriteAllText(Path.Combine(dir, "appsettings.json"), "{ json_invalido: ");

            var ex = Assert.Throws<FatalBootstrapException>(
                () => ConfigurationLoader.Cargar("Production", [], dir));
            Assert.NotNull(ex.InnerException);
        }
        finally
        {
            EliminarDirTemporal(dir);
        }
    }

    [Fact]
    public void BootstrapResult_AlDisponerse_InvocaDisposeDeConfigurationRoot()
    {
        var espia = new SpyConfigurationRoot();

        var resultado = new BootstrapResult(espia, "Production", Serilog.Core.Logger.None, new DummyServiceProvider());
        Assert.False(resultado.Disposed);
        Assert.False(espia.FueDesechado);

        resultado.Dispose();
        Assert.True(resultado.Disposed);
        Assert.True(espia.FueDesechado);

        resultado.Dispose();
        Assert.True(resultado.Disposed);
    }

    [Theory]
    [InlineData("Development", "SICAFIN (Desarrollo)", "Debug")]
    [InlineData("QA", "SICAFIN (QA)", "Debug")]
    [InlineData("Staging", "SICAFIN (Staging)", "Information")]
    [InlineData("Production", "SICAFIN", "Warning")]
    public void CargaConfiguracion_PorEntorno_CargaValoresEsperados(
        string entorno,
        string nombreEsperado,
        string nivelLogEsperado)
    {
        string dirDesktop = Path.Combine(RepoRoot.Encontrar(), "SICAFIN.Desktop");
        IConfigurationRoot config = ConfigurationLoader.Cargar(entorno, [], dirDesktop);
        try
        {
            Assert.Equal(nombreEsperado, config["Application:Name"]);
            Assert.Equal(nivelLogEsperado, config["Serilog:MinimumLevel:Default"]);
        }
        finally
        {
            (config as IDisposable)?.Dispose();
        }
    }

    private sealed class DummyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private static void ConVariablesEntorno(IReadOnlyDictionary<string, string?> valores, Action accion)
    {
        var originales = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (string clave in valores.Keys)
        {
            originales[clave] = Environment.GetEnvironmentVariable(clave);
        }

        foreach (var (clave, valor) in valores)
        {
            Environment.SetEnvironmentVariable(clave, valor);
        }

        try
        {
            accion();
        }
        finally
        {
            foreach (var (clave, valor) in originales)
            {
                Environment.SetEnvironmentVariable(clave, valor);
            }
        }
    }

    private static string CrearDirTemporal()
    {
        string path = Path.Combine(Path.GetTempPath(), "SICAFIN_F2_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void EliminarDirTemporal(string path)
    {
        try
        {
            Directory.Delete(path, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class SpyConfigurationRoot : IConfigurationRoot, IDisposable
    {
        private readonly Dictionary<string, string?> _datos = new(StringComparer.OrdinalIgnoreCase);

        public bool FueDesechado { get; private set; }

        public string? this[string key]
        {
            get => _datos.TryGetValue(key, out string? valor) ? valor : null;
            set => _datos[key] = value;
        }

        public IEnumerable<IConfigurationProvider> Providers => Array.Empty<IConfigurationProvider>();

        public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();

        public IChangeToken GetReloadToken() => new CancellationChangeToken(CancellationToken.None);

        public IConfigurationSection GetSection(string key) =>
            new ConfigurationSection(new ConfigurationRoot(new List<IConfigurationProvider>()), key);

        public void Reload()
        {
        }

        public void Dispose() => FueDesechado = true;
    }
}

[CollectionDefinition("BootstrapLifecycle", DisableParallelization = true)]
public sealed class BootstrapLifecycleDefinition
{
}
