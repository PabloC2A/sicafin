using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class RangoMoraTests
{
    [Fact]
    public void CrearRangoMora_DesdeMayorQueHasta_Lanza()
    {
        Assert.Contains("Los días hasta no pueden ser menores que los días desde", Assert.Throws<DomainException>(() =>
            RangoMora.Crear("A2", "De 1 a 15", 15, 1, 2m, Guid.CreateVersion7())).Message);
    }

    [Fact]
    public void RangoMora_Cubre_DiasDelPeldano()
    {
        var rango = RangoMora.Crear("A2", "De 1 a 15 días", 1, 15, 2m, Guid.CreateVersion7());
        Assert.True(rango.Cubre(10));
        Assert.False(rango.Cubre(16));

        var castigada = RangoMora.Crear("E", "Castigada", null, null, 100m, Guid.CreateVersion7());
        Assert.False(castigada.Cubre(500));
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
    public void Rango_ActualizarProvision_Ok()
    {
        var r = RangoMora.Crear("A1", "Normal", 0, 0, 1m, Guid.CreateVersion7());
        r.ActualizarProvision(2.5m);
        Assert.Equal(2.5m, r.ProvisionPorcentaje);
    }

    [Fact]
    public void Rango_ActualizarProvision_FueraDeRangoOTresDecimales_Lanza()
    {
        var r = RangoMora.Crear("A1", "Normal", 0, 0, 1m, Guid.CreateVersion7());
        Assert.Contains("La provisión debe estar entre", Assert.Throws<DomainException>(() => r.ActualizarProvision(-1m)).Message);
        Assert.Contains("La provisión debe estar entre", Assert.Throws<DomainException>(() => r.ActualizarProvision(101m)).Message);
        Assert.Contains("La provisión admite máximo", Assert.Throws<DomainException>(() => r.ActualizarProvision(1.111m)).Message);
    }

    [Fact]
    public void Rango_Crear_CodigoVacioOProvisionInvalida_Lanza()
    {
        Assert.Contains("El código del rango es obligatorio", Assert.Throws<DomainException>(() => RangoMora.Crear("", "X", 0, 5, 1m, Guid.CreateVersion7())).Message);
        Assert.Contains("La provisión debe estar entre", Assert.Throws<DomainException>(() => RangoMora.Crear("A1", "X", 0, 5, 150m, Guid.CreateVersion7())).Message);
        Assert.Contains("El rango debe pertenecer a una canasta", Assert.Throws<DomainException>(() => RangoMora.Crear("A1", "X", 0, 5, 1m, Guid.Empty)).Message);
    }
}
