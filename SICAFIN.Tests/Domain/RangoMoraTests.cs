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
}
