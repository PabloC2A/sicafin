using SICAFIN.Domain.Aportes;

namespace SICAFIN.Tests.Domain;

public sealed class AporteCuentaTests
{
    private static readonly Guid ClienteId = Guid.CreateVersion7();
    private static readonly Guid ProductoId = Guid.CreateVersion7();
    private static readonly Guid SucursalId = Guid.CreateVersion7();

    private static CuentaAporte Abrir() =>
        CuentaAporte.Abrir("APO-01-000001", ClienteId, ProductoId, SucursalId, 10m, new DateOnly(2026, 1, 1));

    [Fact]
    public void Comprar_SumaCertificadosYTotal()
    {
        var cuenta = Abrir();
        cuenta.Comprar(5, "CAJERO1");

        Assert.Equal(5, cuenta.Certificados);
        Assert.Equal(50m, cuenta.Total);
    }

    [Fact]
    public void Cerrar_SinCertificados_Lanza()
    {
        var cuenta = Abrir();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            cuenta.Cerrar("CAJERO1"));
    }

    [Fact]
    public void Cerrar_DevuelveTotalYCierra()
    {
        var cuenta = Abrir();
        cuenta.Comprar(5, "CAJERO1");

        var total = cuenta.Cerrar("CAJERO1");

        Assert.Equal(50m, total);
        Assert.Equal(EstadoCuentaAporte.Cerrada, cuenta.Estado);
    }
}
