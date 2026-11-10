using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Domain;

/// <summary>Provisión de cartera: cálculo del monto y un solo asiento.</summary>
public sealed class ProvisionCarteraTests
{

    [Fact]
    public void ProvisionCartera_CalculaMonto()
    {
        var p = ProvisionCartera.Crear(new DateOnly(2026, 2, 28), Guid.CreateVersion7(), "B1", 1000m, 5m, 50m);
        Assert.Equal(50m, p.Monto);
    }

    [Fact]
    public void Provision_DobleAsiento_Lanza()
    {
        var provision = ProvisionCartera.Crear(new DateOnly(2026, 1, 31), Guid.CreateVersion7(), "A1", 1000m, 1m, 10m);
        provision.MarcarAsiento(7);
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => provision.MarcarAsiento(8));
    }
}
