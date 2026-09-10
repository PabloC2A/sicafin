using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// F-D3 Mora: base anual configurable, rango abierto, calendario con
/// feriados y cierre que exige mora cubierta.
/// </summary>
public sealed class FD3MoraTests
{
    private static Credito CreditoAprobado(int baseMoraDias)
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5), baseMoraDias);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        return credito;
    }

    [Fact]
    public void MoraCuota_Base360_MayorQueBase365()
    {
        var c360 = CreditoAprobado(360);
        var c365 = CreditoAprobado(365);
        var fecha = new DateOnly(2026, 6, 6);

        var m360 = c360.MoraCuota(c360.Cuotas[0], fecha);
        var m365 = c365.MoraCuota(c365.Cuotas[0], fecha);

        Assert.True(m360 > 0m);
        Assert.True(m365 > 0m);
        Assert.True(m360 > m365);
    }

    [Fact]
    public void BaseMora_FueraDe360o365_Lanza()
    {
        Assert.Throws<DomainException>(() => Credito.Solicitar("CRE-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), null,
            18m, 6m, 100m, 5000m, 24, false, 1200m, 12, new DateOnly(2026, 1, 5), 300));
        Assert.Throws<DomainException>(() => ProductoCredito.Crear("Consumo",
            18m, 100m, 5000m, 24, baseMoraAnualDias: 300));
    }

    [Fact]
    public void Rango_AbiertoSinTecho_CubreHaciaArriba()
    {
        var rango = RangoMora.Crear("E", "Castigada", 361, null, 100m, Guid.CreateVersion7());

        Assert.True(rango.Cubre(500));
        Assert.True(rango.Cubre(361));
        Assert.False(rango.Cubre(100));
    }

    [Fact]
    public void Calendario_EsInhabil_ConsideraFeriado()
    {
        var calendario = CalendarioLaboral.Crear();
        var lunes = new DateOnly(2026, 2, 9);
        var feriado = Feriado.Crear("Carnaval", lunes, lunes);

        Assert.False(calendario.EsInhabil(lunes));
        Assert.True(calendario.EsInhabil(lunes, [feriado]));
        Assert.True(calendario.EsInhabil(new DateOnly(2026, 2, 8)));
    }

    [Fact]
    public void PagoTotal_ConMora_CierraEnPagado()
    {
        var credito = CreditoAprobado(365);
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7));
        var fecha = new DateOnly(2026, 2, 16);
        var total = credito.TotalAdeudado(fecha);

        credito.AplicarPagoConCargos(total, fecha, Guid.CreateVersion7(), "CAJERO1", true);

        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
    }
}
