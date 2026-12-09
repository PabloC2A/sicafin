using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-36")]
public sealed class JerarquiaNormativaPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    public void Crear_NivelYDatosValidos_RetornaEntidadConstruida()
    {
        var resultado = JerarquiaNormativa.Crear(
            8,
            "Instructivos operativos internos",
            "Manual de ventanilla y caja");

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal(8, resultado.Valor.Nivel);
        Assert.Equal("Instructivos operativos internos", resultado.Valor.Nombre);
        Assert.Equal("Manual de ventanilla y caja", resultado.Valor.Ejemplo);
    }

    [Theory]
    [InlineData(-1, "Nivel negativo", "Ejemplo")]
    [InlineData(8, "", "Ejemplo")]
    [InlineData(8, "Nombre válido", "")]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    public void Crear_DatosInvalidos_RetornaErrorFuncional(int nivel, string nombre, string ejemplo)
    {
        var resultado = JerarquiaNormativa.Crear(nivel, nombre, ejemplo);

        Assert.True(resultado.EsFallo);
    }
}
