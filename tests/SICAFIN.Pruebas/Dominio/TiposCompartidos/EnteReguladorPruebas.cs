using SICAFIN.Dominio.Catalogos;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.TiposCompartidos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-36")]
public sealed class EnteReguladorPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_DatosValidos_NormalizaCodigoYConservaNombre()
    {
        var enteId = Guid.CreateVersion7();

        var resultado = EnteRegulador.Crear(enteId, " uafe ", " Unidad de Análisis Financiero y Económico ");

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal(enteId, resultado.Valor.EnteId);
        Assert.Equal("UAFE", resultado.Valor.Codigo);
        Assert.Equal("Unidad de Análisis Financiero y Económico", resultado.Valor.Nombre);
    }

    [Theory]
    [InlineData("", "Nombre válido")]
    [InlineData("   ", "Nombre válido")]
    [InlineData("SEPS", "")]
    [InlineData("SEPS", "   ")]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_CodigoONombreVacios_RetornaErrorFuncional(string codigo, string nombre)
    {
        var resultado = EnteRegulador.Crear(Guid.CreateVersion7(), codigo, nombre);

        Assert.True(resultado.EsFallo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_EnteIdVacio_RetornaErrorFuncional()
    {
        var resultado = EnteRegulador.Crear(Guid.Empty, "SEPS", "Superintendencia de Economía Popular y Solidaria");

        Assert.True(resultado.EsFallo);
    }
}
