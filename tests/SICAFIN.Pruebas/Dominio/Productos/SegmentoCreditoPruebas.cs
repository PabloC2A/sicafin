using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Pruebas.Dominio.Productos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-63")]
public sealed class SegmentoCreditoPruebas
{
    private static readonly DateOnly FechaNorma = new(2026, 11, 1);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public void FijarTasaMaxima_CierraTasaAnteriorYConservaHistorial()
    {
        var segmentoId = Guid.CreateVersion7();
        var tasaInicial = TasaMaxima.Rehidratar(
            Guid.CreateVersion7(),
            segmentoId,
            Guid.CreateVersion7(),
            16_770_000L,
            new DateOnly(2026, 11, 1),
            null,
            Ahora);

        var segmento = SegmentoCredito.Crear(segmentoId, "CONSUMO", "Consumo", [tasaInicial]).Valor;

        var fijacion = segmento.FijarTasaMaxima(
            Guid.CreateVersion7(),
            Tasa.DeMillonesimas(16_500_000L),
            new DateOnly(2026, 12, 1),
            Guid.CreateVersion7(),
            Ahora.AddDays(1),
            FechaNorma);

        Assert.True(fijacion.EsExito);
        Assert.Null(tasaInicial.VigenteHasta);
        var anterior = Assert.Single(segmento.TasasMaximas, t => t.TasaMaximaId == tasaInicial.TasaMaximaId);
        Assert.Equal(new DateOnly(2026, 11, 30), anterior.VigenteHasta);
        Assert.Equal(16_770_000L, segmento.TasaMaximaVigente(new DateOnly(2026, 11, 30))?.Millonesimas);
        Assert.Equal(16_500_000L, segmento.TasaMaximaVigente(new DateOnly(2026, 12, 1))?.Millonesimas);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public void FijarTasaMaxima_ConFechaSolapada_RechazaConEDat006()
    {
        var segmentoId = Guid.CreateVersion7();
        var tasaInicial = TasaMaxima.Rehidratar(
            Guid.CreateVersion7(),
            segmentoId,
            Guid.CreateVersion7(),
            16_770_000L,
            new DateOnly(2026, 11, 1),
            null,
            Ahora);

        var segmento = SegmentoCredito.Crear(segmentoId, "CONSUMO", "Consumo", [tasaInicial]).Valor;

        var fijacion = segmento.FijarTasaMaxima(
            Guid.CreateVersion7(),
            Tasa.DeMillonesimas(16_500_000L),
            new DateOnly(2026, 11, 1),
            Guid.CreateVersion7(),
            Ahora,
            FechaNorma);

        Assert.True(fijacion.EsFallo);
        Assert.Equal(CodigosError.Dat006, fijacion.Error.Codigo);
    }
}
