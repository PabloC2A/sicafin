using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
public sealed class PorcentajeProvisionYRelojNegocioPruebas
{
    [Fact]
    public void RelojNegocio_ALas20HorasDeEcuador_MantieneFechaDelMismoDiaYNoSaltaAlSiguientePorUtc()
    {
        // 2026-12-08T01:00:00Z corresponde a 2026-12-07 20:00:00 en America/Guayaquil (UTC-5).
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 1, 0, 0, TimeSpan.Zero));

        var fecha = RelojNegocio.FechaActual(reloj);

        Assert.Equal(new DateOnly(2026, 12, 7), fecha);
    }

    [Fact]
    public void RelojNegocio_EnGalapagos_UsaMenosSeisHoras()
    {
        // 2026-12-08T05:30:00Z corresponde a 2026-12-07 23:30:00 en Pacific/Galapagos (UTC-6).
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 5, 30, 0, TimeSpan.Zero));

        var fecha = RelojNegocio.FechaActual(reloj, "Pacific/Galapagos");

        Assert.Equal(new DateOnly(2026, 12, 7), fecha);
    }

    [Fact]
    public void PorcentajeProvision_DesdeTasa_ConvierteExactamenteSinErrorDeEscala100x()
    {
        var tasaCincoPorCiento = Tasa.DeMillonesimas(50_000L); // 5 % en escala 10^6
        var provision = PorcentajeProvision.DesdeTasa(tasaCincoPorCiento);

        Assert.True(provision.EsExito);
        Assert.Equal(5_000_000L, provision.Valor.MillonesimasPorcentaje); // 5 % en escala 10^8

        var monto = Dinero.DeCentavos(100_000L); // USD 1000.00
        Assert.Equal(Dinero.DeCentavos(5_000L), provision.Valor.AplicarA(monto)); // USD 50.00
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(100_000_001L)]
    public void PorcentajeProvision_RechazaFueraDeRango(long valorInvalido)
    {
        var resultado = PorcentajeProvision.Crear(valorInvalido);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-COM-PORCENTAJE-RANGO", resultado.Error.Codigo);
    }
}
