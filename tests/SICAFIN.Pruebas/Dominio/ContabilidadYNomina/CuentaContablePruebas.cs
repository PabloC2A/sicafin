using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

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
    [InlineData("2302", "DEC-53")]
    [InlineData("2.3.03.", "DEC-53")]
    [InlineData("230401", "DEC-53")]
    [InlineData("2690", "DEC-51")]
    [InlineData("2903", "DEC-51")]
    [InlineData("2990", "DEC-51")]
    [InlineData("299090", "DEC-51")]
    [InlineData("6", "DEC-57")]
    [InlineData("64", "DEC-57")]
    [InlineData("6.4.05.", "DEC-57")]
    [Trait("Criterio", "SCRUM-37/CA-4")]
    public void ValidarMovimiento_CuentaExcluida_IdentificaLaDecision(string codigo, string decision)
    {
        var resultado = CuentaContable.ValidarMovimiento(codigo, tieneSubcuentas: false);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-CON-010", resultado.Error.Codigo);
        Assert.Contains(decision, resultado.Error.Mensaje, StringComparison.Ordinal);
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
