using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-114")]
public sealed class CierreEjercicioPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-2")]
    [Trait("Criterio", "SCRUM-114/CA-3")]
    public void CierreEjercicio_EjemploNormativoMilDolares_Reserva300YReparte700ProporcionalAlCentavo()
    {
        var ejercicioId = Guid.CreateVersion7();
        var socioA = Guid.Parse("01920000-0000-7000-8000-000000000001");
        var socioB = Guid.Parse("01920000-0000-7000-8000-000000000002");
        var resolucionId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();

        var cierreRes = CierreEjercicio.Crear(
            ejercicioId,
            excedenteSocios: Dinero.DeDolares(1000m),
            utilidadTerceros: Dinero.DeDolares(250m));
        Assert.True(cierreRes.EsExito);

        var cierre = cierreRes.Valor;
        Assert.True(cierre.EsExcedente);
        Assert.Equal(125_000L, cierre.Resultado.Centavos);
        Assert.Equal(100_000L, cierre.ExcedenteSocios.Centavos);
        Assert.Equal(25_000L, cierre.UtilidadTerceros.Centavos);

        var pct30 = Tasa.DePorcentaje(30m);
        var reservaRes = cierre.AsignarReserva(pct30, pct30, asientoId);
        Assert.True(reservaRes.EsExito);
        Assert.Equal(30_000L, reservaRes.Valor.Valor.Centavos);

        var distRes = cierre.Distribuir(
            BaseRepartoExcedente.AhorroPromedio,
            [
                new BaseSocioExcedente(socioA, Dinero.DeDolares(6000m)),
                new BaseSocioExcedente(socioB, Dinero.DeDolares(4000m)),
            ],
            resolucionId);
        Assert.True(distRes.EsExito);

        var dist = distRes.Valor;
        Assert.Equal(70_000L, dist.Monto.Centavos);
        Assert.Equal(2, dist.DetalleSocios.Count);
        Assert.Equal(42_000L, dist.DetalleSocios.Single(s => s.SocioId == socioA).Valor.Centavos);
        Assert.Equal(28_000L, dist.DetalleSocios.Single(s => s.SocioId == socioB).Valor.Centavos);

        var aprobar = cierre.Aprobar(resolucionId);
        Assert.True(aprobar.EsExito);
        Assert.True(cierre.Aprobado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-3")]
    public void Distribuir_ConResiduoDeRedondeo_AsignaDiferenciaParaSumaExacta()
    {
        var cierre = CierreEjercicio.Crear(Guid.CreateVersion7(), Dinero.DeCentavos(10_000), Dinero.Cero).Valor;
        Assert.True(cierre.AsignarReserva(Tasa.Cero, Tasa.Cero, Guid.CreateVersion7()).EsExito);

        var s1 = Guid.Parse("01920000-0000-7000-8000-000000000011");
        var s2 = Guid.Parse("01920000-0000-7000-8000-000000000012");
        var s3 = Guid.Parse("01920000-0000-7000-8000-000000000013");

        var dist = cierre.Distribuir(
            BaseRepartoExcedente.InteresesPagados,
            [
                new BaseSocioExcedente(s1, Dinero.DeCentavos(10_000)),
                new BaseSocioExcedente(s2, Dinero.DeCentavos(10_000)),
                new BaseSocioExcedente(s3, Dinero.DeCentavos(10_000)),
            ],
            Guid.CreateVersion7());

        Assert.True(dist.EsExito);
        Assert.Equal(10_000L, dist.Valor.DetalleSocios.Sum(static d => d.Valor.Centavos));
        Assert.Contains(dist.Valor.DetalleSocios, static d => d.Valor.Centavos == 3_334L);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-2")]
    public void AsignarReserva_MenorAlMinimoParametrizado_RetornaErrorFuncional()
    {
        var cierre = CierreEjercicio.Crear(Guid.CreateVersion7(), Dinero.DeDolares(500m), Dinero.Cero).Valor;

        var res = cierre.AsignarReserva(Tasa.DePorcentaje(20m), Tasa.DePorcentaje(30m), Guid.CreateVersion7());
        Assert.True(res.EsFallo);
        Assert.Equal("E-CON-RESERVA-MINIMA", res.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-114/CA-4")]
    public void CierreEjercicio_ConPerdida_RechazaReservaYRepartoYApruebaSoloResultado()
    {
        var cierre = CierreEjercicio.Crear(
            Guid.CreateVersion7(),
            excedenteSocios: Dinero.DeDolares(-150m),
            utilidadTerceros: Dinero.DeDolares(50m)).Valor;

        Assert.False(cierre.EsExcedente);
        Assert.Equal(-10_000L, cierre.Resultado.Centavos);

        var reserva = cierre.AsignarReserva(Tasa.DePorcentaje(30m), Tasa.DePorcentaje(30m), Guid.CreateVersion7());
        Assert.True(reserva.EsFallo);
        Assert.Equal("E-CON-PERDIDA-SIN-REPARTO", reserva.Error.Codigo);

        var aprobar = cierre.Aprobar(Guid.CreateVersion7());
        Assert.True(aprobar.EsExito);
        Assert.Null(cierre.ReservaLegal);
        Assert.Null(cierre.DistribucionExcedente);
    }
}
