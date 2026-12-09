using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-37")]
public sealed class CuentaContablePruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-3")]
    public void ValidarMovimiento_ConSubcuentas_DevuelveRechazoDeDominio()
    {
        var resultado = CuentaContable.ValidarMovimiento("1101", tieneSubcuentas: true);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-CON-012", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData("2302", "obligaciones propias")]
    [InlineData("2.3.03.", "obligaciones propias")]
    [InlineData("230401", "obligaciones propias")]
    [InlineData("2690", "fondos de terceros")]
    [InlineData("2903", "fondos de terceros")]
    [InlineData("2990", "fondos de terceros")]
    [InlineData("299090", "fondos de terceros")]
    [InlineData("6", "6404")]
    [InlineData("64", "6404")]
    [InlineData("6.4.05.", "6404")]
    [Trait("Criterio", "SCRUM-37/CA-4")]
    public void ValidarMovimiento_CuentaExcluida_IdentificaLaReglaContable(string codigo, string reglaEsperada)
    {
        var resultado = CuentaContable.ValidarMovimiento(codigo, tieneSubcuentas: false);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-CON-010", resultado.Error.Codigo);
        Assert.Contains(reglaEsperada, resultado.Error.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("110105")]
    [InlineData("6.4.04.")]
    [Trait("Criterio", "SCRUM-37/CA-4")]
    public void ValidarMovimiento_CuentaHojaNoExcluida_SuperaLaValidacion(string codigo)
    {
        var resultado = CuentaContable.ValidarMovimiento(codigo, tieneSubcuentas: false);

        Assert.True(resultado.EsExito);
    }
}
