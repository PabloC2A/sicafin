using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;

namespace SICAFIN.Pruebas.Dominio.GestionDocumental;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-36")]
public sealed class PoliticaRetencionPruebas
{
    [Theory]
    [InlineData("FISICO", SoporteRetencion.Fisico)]
    [InlineData("DIGITAL", SoporteRetencion.Digital)]
    [InlineData("fisico", SoporteRetencion.Fisico)]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    public void ParsearSoporte_ValoresValidos_MapeaSoporteCorrecto(string texto, SoporteRetencion esperado)
    {
        var resultado = PoliticaRetencion.ParsearSoporte(texto);

        Assert.True(resultado.EsExito);
        Assert.Equal(esperado, resultado.Valor);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    public void Crear_PoliticaValida_RetornaExito()
    {
        var id = Guid.CreateVersion7();
        var articuloId = Guid.Parse("7cf797de-84a9-5dec-b153-f8f0e4032710");

        var resultado = PoliticaRetencion.Crear(
            id,
            "EXPEDIENTE_SOCIO",
            SoporteRetencion.Digital,
            "fin de la relacion",
            15,
            articuloId);

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal(id, resultado.Valor.PoliticaRetencionId);
        Assert.Equal("EXPEDIENTE_SOCIO", resultado.Valor.TipoRegistro);
        Assert.Equal("DIGITAL", resultado.Valor.SoporteComoTexto());
        Assert.Equal(15, resultado.Valor.Anios);
        Assert.Equal(articuloId, resultado.Valor.ArticuloId);
    }

    [Theory]
    [InlineData(-1, "EXPEDIENTE", "fin", false)]
    [InlineData(10, "", "fin", false)]
    [InlineData(10, "EXPEDIENTE", "", false)]
    [InlineData(10, "EXPEDIENTE", "fin", true)]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    public void Crear_DatosInvalidos_RetornaErrorFuncional(int anios, string tipo, string evento, bool articuloVacio)
    {
        var articuloId = articuloVacio ? Guid.Empty : Guid.Parse("7cf797de-84a9-5dec-b153-f8f0e4032710");

        var resultado = PoliticaRetencion.Crear(
            Guid.CreateVersion7(),
            tipo,
            SoporteRetencion.Fisico,
            evento,
            anios,
            articuloId);

        Assert.True(resultado.EsFallo);
    }
}
