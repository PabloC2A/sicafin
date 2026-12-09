using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-89")]
public sealed class FactorRiesgoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public void Crear_ConDatosValidos_ConservaDimensionPesoYVersion()
    {
        var resultado = Crear(DimensionFactorRiesgo.Geografia, "Zona fronteriza", 250_000, 1);

        Assert.True(resultado.EsExito);
        Assert.Equal("GEOGRAFIA", resultado.Valor.DimensionComoTexto());
        Assert.Equal(250_000, resultado.Valor.Peso.Millonesimas);
        Assert.Equal(1, resultado.Valor.MetodologiaVersion);
    }

    [Theory]
    [InlineData(99, "Zona", 1, 0, "E-PLA-FACTOR-DIMENSION")]
    [InlineData(0, " ", 1, 0, "E-PLA-FACTOR-DESCRIPCION")]
    [InlineData(0, "Zona", 0, 0, "E-PLA-FACTOR-PESO")]
    [InlineData(0, "Zona", 1_000_000_000, 0, "E-PLA-FACTOR-PESO")]
    [InlineData(0, "Zona", 1, -1, "E-PLA-FACTOR-METODOLOGIA")]
    public void Crear_ConDatosInvalidos_Rechaza(int dimension, string descripcion, long peso, int version, string codigo)
    {
        var resultado = Crear((DimensionFactorRiesgo)dimension, descripcion, peso, version);

        Assert.True(resultado.EsFallo);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    [Theory]
    [InlineData("CONTRAPARTE", DimensionFactorRiesgo.Contraparte)]
    [InlineData(" canal ", DimensionFactorRiesgo.Canal)]
    public void ParsearDimension_ReconoceElTextoPersistido(string texto, DimensionFactorRiesgo esperada)
    {
        Assert.Equal(esperada, FactorRiesgo.ParsearDimension(texto).Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData("OTRA")]
    public void ParsearDimension_ConTextoDesconocido_Rechaza(string? texto)
    {
        Assert.Equal("E-PLA-FACTOR-DIMENSION", FactorRiesgo.ParsearDimension(texto).Error.Codigo);
    }

    private static SICAFIN.Dominio.Comun.Resultado<FactorRiesgo> Crear(
        DimensionFactorRiesgo dimension, string descripcion, long peso, int version) =>
        FactorRiesgo.Crear(Guid.CreateVersion7(), dimension, descripcion, SICAFIN.Dominio.Comun.Tasa.DeMillonesimas(peso), version);
}
