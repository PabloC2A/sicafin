using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Domain;

public class ValidadorCedulaTests
{
    [Theory]
    [InlineData("1101010104", true)]
    [InlineData("1701234567", true)]
    [InlineData("0912345675", true)]
    [InlineData("0102030405", false)]
    [InlineData("2512345678", false)]
    [InlineData("123456789", false)]
    [InlineData("12345678901", false)]
    [InlineData("abcdefghij", false)]
    [InlineData("", false)]
    [InlineData("0000000000", false)]
    [InlineData("1101010100", false)]
    public void EsValida_RetornaResultadoCorrecto(string cedula, bool esperado)
    {
        var resultado = ValidadorCedula.EsValida(cedula);
        Assert.Equal(esperado, resultado);
    }

    [Theory]
    [InlineData("1101010104001", true)]
    [InlineData("1101010104002", false)]
    [InlineData("12345", false)]
    [InlineData("", false)]
    public void EsRucValido_RetornaResultadoCorrecto(string ruc, bool esperado)
    {
        var resultado = ValidadorCedula.EsRucValido(ruc);
        Assert.Equal(esperado, resultado);
    }
}
