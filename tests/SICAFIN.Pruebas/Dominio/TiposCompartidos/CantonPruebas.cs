using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Territorio;

namespace SICAFIN.Pruebas.Dominio.TiposCompartidos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-33")]
public sealed class CantonPruebas
{
    [Fact]
    public void Crear_ConDatosValidos_RecortaYConservaDependencia()
    {
        var resultado = Canton.Crear("EC-01-01", "EC-01", " Quito ");

        Assert.True(resultado.EsExito);
        Assert.Equal("EC-01-01", resultado.Valor.CantonId);
        Assert.Equal("EC-01", resultado.Valor.ProvinciaId);
        Assert.Equal("Quito", resultado.Valor.Nombre);
    }

    [Theory]
    [InlineData(null, "EC-01", "Quito", "E-REG-CANTON-ID")]
    [InlineData("EC-01-01", " ", "Quito", "E-REG-CANTON-PROVINCIA")]
    [InlineData("EC-01-01", "1234567890123456789012345678901", "Quito", "E-REG-CANTON-PROVINCIA")]
    [InlineData("EC-01-01", "EC-01", " ", "E-REG-CANTON-NOMBRE")]
    public void Crear_ConDatoRequeridoInvalido_Rechaza(string? id, string? provinciaId, string? nombre, string error)
    {
        var resultado = Canton.Crear(id, provinciaId, nombre);

        Assert.True(resultado.EsFallo);
        Assert.Equal(error, resultado.Error.Codigo);
    }

    [Fact]
    public void Actualizar_ConDatosValidos_ActualizaProvinciaYNombre()
    {
        var canton = Canton.Crear("1701", "17", "Quito").Valor;

        var resultado = canton.Actualizar(" 17 ", " Distrito Metropolitano de Quito ");

        Assert.True(resultado.EsExito);
        Assert.Equal("17", canton.ProvinciaId);
        Assert.Equal("Distrito Metropolitano de Quito", canton.Nombre);
    }
}
