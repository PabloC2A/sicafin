using System;
using System.Collections.Generic;
using SICAFIN.Infrastructure;

namespace SICAFIN.Tests.Infrastructure;

[Collection("BootstrapLifecycle")]
public sealed class RutaBaseDatosEntornoTests
{
    [Fact]
    public void EntornoActual_SinVariables_RetornaDevelopment()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_ENVIRONMENT"] = null, ["DOTNET_ENVIRONMENT"] = null },
            () => Assert.Equal("Development", RutaBaseDatos.EntornoActual()));
    }

    [Fact]
    public void EntornoActual_ConSicafinEnvironment_TienePrecedenciaSobreDotnetEnvironment()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_ENVIRONMENT"] = "QA", ["DOTNET_ENVIRONMENT"] = "Production" },
            () => Assert.Equal("QA", RutaBaseDatos.EntornoActual()));
    }

    [Theory]
    [InlineData("qa", "QA")]
    [InlineData("QA", "QA")]
    [InlineData("staging", "Staging")]
    [InlineData("PRODUCTION", "Production")]
    [InlineData("development", "Development")]
    public void EntornoActual_NormalizaSinImportarMayusculas(string valor, string esperado)
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_ENVIRONMENT"] = valor, ["DOTNET_ENVIRONMENT"] = null },
            () => Assert.Equal(esperado, RutaBaseDatos.EntornoActual()));
    }

    [Fact]
    public void EntornoActual_ConValorNoReconocido_NoLanzaYCaeADevelopment()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_ENVIRONMENT"] = "Testing", ["DOTNET_ENVIRONMENT"] = null },
            () => Assert.Equal("Development", RutaBaseDatos.EntornoActual()));
    }

    [Fact]
    public void ClaveCifrado_EnDevelopment_SinVariable_UsaClaveRespaldoDesarrollo()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_DB_KEY"] = null },
            () => Assert.Equal(RutaBaseDatos.ClaveRespaldoDesarrollo, RutaBaseDatos.ClaveCifrado("Development")));
    }

    [Theory]
    [InlineData("QA")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void ClaveCifrado_FueraDeDevelopment_SinVariable_Lanza(string entorno)
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_DB_KEY"] = null },
            () =>
            {
                var ex = Assert.Throws<InvalidOperationException>(() => RutaBaseDatos.ClaveCifrado(entorno));
                Assert.Contains(entorno, ex.Message, StringComparison.Ordinal);
                Assert.Contains("SICAFIN_DB_KEY", ex.Message, StringComparison.Ordinal);
            });
    }

    [Theory]
    [InlineData("QA")]
    [InlineData("Staging")]
    [InlineData("Production")]
    [InlineData("Development")]
    public void ClaveCifrado_ConVariableValida_LaUsaSinImportarElEntorno(string entorno)
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_DB_KEY"] = "clave-qa-de-pruebas-2026" },
            () => Assert.Equal("clave-qa-de-pruebas-2026", RutaBaseDatos.ClaveCifrado(entorno)));
    }

    [Fact]
    public void ClaveCifrado_ConVariableMenorA8Caracteres_LaIgnoraYAplicaPoliticaDelEntorno()
    {
        ConVariablesEntorno(
            new Dictionary<string, string?> { ["SICAFIN_DB_KEY"] = "corta" },
            () =>
            {
                Assert.Equal(RutaBaseDatos.ClaveRespaldoDesarrollo, RutaBaseDatos.ClaveCifrado("Development"));
                Assert.Throws<InvalidOperationException>(() => RutaBaseDatos.ClaveCifrado("QA"));
            });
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
}
