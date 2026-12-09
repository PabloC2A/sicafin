using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Territorio;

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

    [Fact]
    public void Actualizar_ConNombreValido_ActualizaYConservaId()
    {
        var provincia = Provincia.Crear("17", "Pichincha").Valor;

        var resultado = provincia.Actualizar(" Pichincha Norte ");

        Assert.True(resultado.EsExito);
        Assert.Equal("17", provincia.ProvinciaId);
        Assert.Equal("Pichincha Norte", provincia.Nombre);
    }

    [Fact]
    public void Actualizar_ConNombreInvalido_RechazaYConservaValorPrevio()
    {
        var provincia = Provincia.Crear("17", "Pichincha").Valor;

        var resultado = provincia.Actualizar(" ");

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-REG-PROVINCIA-NOMBRE", resultado.Error.Codigo);
        Assert.Equal("Pichincha", provincia.Nombre);
    }
}
