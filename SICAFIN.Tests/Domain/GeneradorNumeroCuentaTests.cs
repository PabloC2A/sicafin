using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class GeneradorNumeroCuentaTests
{
    [Theory]
    [InlineData("AHO", "01", 1, "AHO-01-000001")]
    [InlineData("CRE", "02", 123, "CRE-02-000123")]
    [InlineData("APO", "99", 999999, "APO-99-999999")]
    public void Generar_FormatoCorrecto(string prefijo, string sucursal, int secuencial, string esperado)
    {
        var resultado = GeneradorNumeroCuenta.Generar(prefijo, sucursal, secuencial);
        Assert.Equal(esperado, resultado);
        Assert.True(GeneradorNumeroCuenta.EsValido(resultado, prefijo));
    }

    [Theory]
    [InlineData("AHO-01-000001", "AHO", true)]
    [InlineData("CRE-02-000123", "CRE", true)]
    [InlineData("APO-99-999999", "APO", true)]
    [InlineData("AHO-01-000001", "CRE", false)]
    [InlineData("AHO-00-000001", "AHO", false)]
    [InlineData("AHO-01-000000", "AHO", false)]
    [InlineData("AHO-1-000001", "AHO", false)]
    [InlineData("XYZ-01-000001", "AHO", false)]
    [InlineData("", "AHO", false)]
    public void EsValido_VerificaEstructura(string numero, string prefijo, bool esperado)
    {
        Assert.Equal(esperado, GeneradorNumeroCuenta.EsValido(numero, prefijo));
    }

    [Fact]
    public void Generar_PrefijoInvalido_Lanza()
    {
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("XYZ", "01", 1));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("", "01", 1));
    }

    [Fact]
    public void Generar_SucursalInvalida_Lanza()
    {
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "00", 1));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "100", 1));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "AB", 1));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "", 1));
    }

    [Fact]
    public void Generar_SecuencialInvalido_Lanza()
    {
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "01", 0));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "01", -1));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("AHO", "01", 1000000));
    }
}
