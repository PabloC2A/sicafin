using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Ahorros;
using System.Reflection;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Domain;

public class ValidadorCedulaTests
{
    [Theory]
    [InlineData("1101010104", true)]
    [InlineData("1701234567", true)]
    [InlineData("0912345675", true)]
    [InlineData("3001234560", true)]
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

    [Fact]
    public void EsValida_Provincia30Extranjeros_Acepta()
    {
        Assert.True(ValidadorCedula.EsValida("3001234560"));
    }

    [Theory]
    [InlineData("1101010104001", true)]
    [InlineData("1792080339001", true)]
    [InlineData("1760001550001", true)]
    [InlineData("1101010104002", false)]
    [InlineData("1770011674001", false)]
    [InlineData("12345", false)]
    [InlineData("", false)]
    public void EsRucValido_RetornaResultadoCorrecto(string ruc, bool esperado)
    {
        var resultado = ValidadorCedula.EsRucValido(ruc);
        Assert.Equal(esperado, resultado);
    }

    [Fact]
    public void ValidadorCedula_DigitosUnicodeNoAscii_SonRechazados()
    {
        Assert.False(ValidadorCedula.EsValida("١٧١٠٠٣٤٠٦٥"));
        Assert.False(ValidadorCedula.EsRucValido("١٧١٠٠٣٤٠٦٥001"));
    }
}
