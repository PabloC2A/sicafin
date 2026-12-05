using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.TiposCompartidos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-33")]
public sealed class ParroquiaPruebas
{
    [Fact]
    public void Crear_ConDatosValidos_RecortaYConservaTipoYDependencia()
    {
        var resultado = Parroquia.Crear("EC-01-01-001", "EC-01-01", " Centro ", TipoParroquia.Urbana);

        Assert.True(resultado.EsExito);
        Assert.Equal("EC-01-01-001", resultado.Valor.ParroquiaId);
        Assert.Equal("EC-01-01", resultado.Valor.CantonId);
        Assert.Equal("Centro", resultado.Valor.Nombre);
        Assert.Equal(TipoParroquia.Urbana, resultado.Valor.Tipo);
    }

    [Theory]
    [InlineData(null, "EC-01-01", "Centro", TipoParroquia.Urbana, "E-REG-PARROQUIA-ID")]
    [InlineData("EC-01-01-001", " ", "Centro", TipoParroquia.Urbana, "E-REG-PARROQUIA-CANTON")]
    [InlineData("EC-01-01-001", "EC-01-01", " ", TipoParroquia.Urbana, "E-REG-PARROQUIA-NOMBRE")]
    [InlineData("EC-01-01-001", "EC-01-01", "Centro", (TipoParroquia)99, "E-REG-PARROQUIA-TIPO")]
    public void Crear_ConDatoRequeridoInvalido_Rechaza(string? id, string? cantonId, string? nombre, TipoParroquia tipo, string error)
    {
        var resultado = Parroquia.Crear(id, cantonId, nombre, tipo);

        Assert.True(resultado.EsFallo);
        Assert.Equal(error, resultado.Error.Codigo);
    }
}
