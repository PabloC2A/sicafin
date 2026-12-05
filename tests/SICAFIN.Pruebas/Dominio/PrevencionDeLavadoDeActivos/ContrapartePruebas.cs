using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-44")]
public sealed class ContrapartePruebas
{
    [Theory]
    [InlineData(0, "BAJO")]
    [InlineData(333_333, "BAJO")]
    [InlineData(333_334, "MEDIO")]
    [InlineData(666_666, "MEDIO")]
    [InlineData(666_667, "ALTO")]
    [InlineData(1_000_000, "ALTO")]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_ClasificaYActualizaNivel(long valor, string nivel)
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        var fecha = new DateOnly(2026, 12, 1);
        var factor = Guid.CreateVersion7();
        var resultado = contraparte.Perfilar(fecha, 1, [(factor, valor, 1_000_000L, 1_000_000L)]);
        Assert.True(resultado.EsExito);
        Assert.Equal(valor, resultado.Valor.PuntajeTotal);
        Assert.Equal(nivel, resultado.Valor.Nivel);
        Assert.Equal(nivel, contraparte.NivelRiesgoActual);
        Assert.Equal(fecha, resultado.Valor.Fecha);
        Assert.Equal(1, resultado.Valor.MetodologiaVersion);
        Assert.Equal(factor, Assert.Single(resultado.Valor.Detalles).FactorId);
        Assert.Equal(valor, resultado.Valor.Detalles[0].ValorPonderado);
        Assert.NotEqual(Guid.Empty, resultado.Valor.PerfilRiesgoId);
        Assert.Equal(contraparte.ContraparteId, resultado.Valor.ContraparteId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_RedondeaCadaDetalleAritmeticaEntera()
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        var resultado = contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(Guid.CreateVersion7(), 1L, 500_000L, 1_000_000L)]);
        Assert.True(resultado.EsExito);
        Assert.Equal(1, resultado.Valor.PuntajeTotal);
    }

    [Theory]
    [InlineData(-1, 1, 1_000_000)]
    [InlineData(1_000_001, 1, 1_000_000)]
    [InlineData(1, -1, 1_000_000)]
    [InlineData(1, 1_000_001, 1_000_000)]
    [InlineData(1, 1, 1_000_001)]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_RechazaValoresInvalidosSinCambiarNivel(long probabilidad, long impacto, long peso)
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        Assert.True(contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(Guid.CreateVersion7(), 1_000_000L, 1_000_000L, 1_000_000L)]).EsExito);
        var resultado = contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(Guid.CreateVersion7(), probabilidad, impacto, peso)]);
        Assert.True(resultado.EsFallo);
        Assert.Equal("ALTO", contraparte.NivelRiesgoActual);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_RechazaFactoresRepetidosSinCambiarNivel()
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        var factor = Guid.CreateVersion7();
        var resultado = contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(factor, 0L, 0L, 500_000L), (factor, 0L, 0L, 500_000L)]);
        Assert.True(resultado.EsFallo);
        Assert.Null(contraparte.NivelRiesgoActual);
    }
}
