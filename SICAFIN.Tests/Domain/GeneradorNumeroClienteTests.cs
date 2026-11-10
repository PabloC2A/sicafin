using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Domain;

public class GeneradorNumeroClienteTests
{
    [Fact]
    public void Generar_FormatoSucursalMasSecuencial()
    {
        Assert.Equal("CLI-01-000001", GeneradorNumeroCliente.Generar("01", 1));
        Assert.Equal("CLI-01-000123", GeneradorNumeroCliente.Generar("01", 123));
    }

    [Fact]
    public void Generar_SecuencialesDistintosProducenNumerosDistintos()
    {
        var primero = GeneradorNumeroCliente.Generar("01", 1);
        var segundo = GeneradorNumeroCliente.Generar("01", 2);

        Assert.NotEqual(primero, segundo);
    }

    [Theory]
    [InlineData("CLI-01-000001", true)]
    [InlineData("CLI-12-999999", true)]
    [InlineData("CLI-01-000000", false)] // secuencial cero
    [InlineData("CLI-1-000001", false)] // código de 1 dígito
    [InlineData("CLI-01-123", false)] // secuencial corto
    [InlineData("AH-01-000001", false)] // prefijo erróneo
    [InlineData("", false)]
    public void EsValido_ValidaFormato(string numero, bool esperado)
    {
        Assert.Equal(esperado, GeneradorNumeroCliente.EsValido(numero));
    }

    [Fact]
    public void Generar_LanzaExcepcionSinCodigoSucursal()
    {
        Assert.Contains("El código de sucursal es obligatorio para numerar al cliente", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("", 1)).Message);
    }

    [Fact]
    public void Generar_LanzaExcepcionConSecuencialNoPositivo()
    {
        Assert.Contains("El secuencial debe estar entre", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("01", 0)).Message);
    }

    [Fact]
    public void Generar_ReglasDeNegocio_ValidadorCoherente()
    {
        Assert.True(GeneradorNumeroCliente.EsValido(GeneradorNumeroCliente.Generar("1", 5)));
        Assert.False(GeneradorNumeroCliente.EsValido("CLI-00-000001"));
        Assert.Contains("El código de sucursal debe ser", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("ABC", 5)).Message);
        Assert.Contains("El secuencial debe estar entre", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("01", 1000000)).Message);
        Assert.Contains("El código de sucursal debe ser", Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("00", 5)).Message);
    }
}
