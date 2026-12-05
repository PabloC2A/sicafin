using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.TiposCompartidos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-33")]
public sealed class ProvinciaPruebas
{
    [Fact]
    public void Crear_ConDatosValidos_RecortaYConservaIdentificador()
    {
        var resultado = Provincia.Crear("EC-01", " Pichincha ");

        Assert.True(resultado.EsExito);
        Assert.Equal("EC-01", resultado.Valor.ProvinciaId);
        Assert.Equal("Pichincha", resultado.Valor.Nombre);
    }

    [Theory]
    [InlineData(null, "Pichincha", "E-REG-PROVINCIA-ID")]
    [InlineData(" ", "Pichincha", "E-REG-PROVINCIA-ID")]
    [InlineData("1234567890123456789012345678901", "Pichincha", "E-REG-PROVINCIA-ID")]
    [InlineData("EC-01", null, "E-REG-PROVINCIA-NOMBRE")]
    [InlineData("EC-01", " ", "E-REG-PROVINCIA-NOMBRE")]
    public void Crear_ConIdentificadorONombreInvalido_Rechaza(string? id, string? nombre, string error)
    {
        var resultado = Provincia.Crear(id, nombre);

        Assert.True(resultado.EsFallo);
        Assert.Equal(error, resultado.Error.Codigo);
    }

    [Fact]
    public void Crear_ConNombreAlLimite_DejaPasar()
    {
        var resultado = Provincia.Crear("EC-01", new string('a', Provincia.LongitudMaximaNombre));

        Assert.True(resultado.EsExito);
    }
}
