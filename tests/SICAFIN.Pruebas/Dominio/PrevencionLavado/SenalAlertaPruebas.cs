using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-89")]
public sealed class SenalAlertaPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public void Crear_ConDatosValidos_RecortaLosTextos()
    {
        var resultado = SenalAlerta.Crear(Guid.CreateVersion7(), " PITUFEO ", " Depositos repartidos ", " Fraccionamiento ");

        Assert.True(resultado.EsExito);
        Assert.Equal("PITUFEO", resultado.Valor.Codigo);
        Assert.Equal("Depositos repartidos", resultado.Valor.Descripcion);
        Assert.Equal("Fraccionamiento", resultado.Valor.Tipologia);
    }

    [Theory]
    [InlineData("", "d", "t", "E-PLA-SENAL-CODIGO")]
    [InlineData("c", " ", "t", "E-PLA-SENAL-DESCRIPCION")]
    [InlineData("c", "d", "", "E-PLA-SENAL-TIPOLOGIA")]
    public void Crear_SinUnTextoObligatorio_Rechaza(string codigo, string descripcion, string tipologia, string error)
    {
        var resultado = SenalAlerta.Crear(Guid.CreateVersion7(), codigo, descripcion, tipologia);

        Assert.True(resultado.EsFallo);
        Assert.Equal(error, resultado.Error.Codigo);
    }
}
