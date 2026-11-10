using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

public sealed class GrupoImpuestoTests
{
    [Fact]
    public void GrupoImpuesto_TramoTraslapado_Lanza()
    {
        var grupo = GrupoImpuesto.Crear("IVA", "Impuesto al valor agregado");
        grupo.AgregarTramo("IVA 12%", 12m, new DateOnly(2023, 1, 1), new DateOnly(2024, 3, 31), "1.1.01.05.05",
            "2.5.05.05");

        Assert.Contains("El tramo se traslapa con 'IVA", Assert.Throws<DomainException>(() =>
            grupo.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 1, 1), null, "1.1.01.05.05", "2.5.05.05")).Message);
    }

    [Fact]
    public void GrupoImpuesto_TasaEn_DevuelveTramoVigente()
    {
        var grupo = GrupoImpuesto.Crear("IVA");
        grupo.AgregarTramo("IVA 12%", 12m, new DateOnly(2023, 1, 1), new DateOnly(2024, 3, 31), "1.1.01.05.05",
            "2.5.05.05");
        grupo.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "1.1.01.05.05", "2.5.05.05");

        Assert.Equal(12m, grupo.TasaEn(new DateOnly(2024, 3, 31)));
        Assert.Equal(15m, grupo.TasaEn(new DateOnly(2024, 4, 1)));
        Assert.Null(grupo.TasaEn(new DateOnly(2022, 6, 1)));

        var tramo = grupo.TramoEn(new DateOnly(2024, 5, 1));
        Assert.NotNull(tramo);
        Assert.Equal("2.5.05.05", tramo.CuentaHaberCodigo);
    }

    [Fact]
    public void GrupoImpuesto_TramoConCuentaInvalida_Lanza()
    {
        var grupo = GrupoImpuesto.Crear("IVA");

        Assert.Contains("La cuenta débito del tramo no es un código SEPS válido", Assert.Throws<DomainException>(() =>
            grupo.AgregarTramo("IVA 15%", 15m, new DateOnly(2024, 4, 1), null, "CAJA", "2.5.05.05")).Message);
    }
}
