using SICAFIN.Domain.Aportes;

namespace SICAFIN.Tests.Domain;

public sealed class CuentaAporteTests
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
    public void Cerrar_SinCertificados_CierraConCeroDevolucion()
    {
        var cuenta = Abrir();
        var total = cuenta.Cerrar("CAJERO1");

        Assert.Equal(0m, total);
        Assert.Equal(EstadoCuentaAporte.Cerrada, cuenta.Estado);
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

    [Fact]
    public void Dividendo_PublicaEventoConEjercicio()
    {
        var cuenta = Abrir();
        cuenta.Comprar(10, "CAJERO1");
        cuenta.AcreditarDividendo(12.50m, "GERENTE1", 2025);
        var ev = Assert.IsType<SICAFIN.Domain.Aportes.Eventos.DividendoAcreditado>(
            cuenta.Eventos.OfType<SICAFIN.Domain.Aportes.Eventos.DividendoAcreditado>().Single());
        Assert.Equal(2025, ev.Ejercicio);
        Assert.Equal(12.50m, ev.Monto);
    }

    [Fact]
    public void Aporte_NominalTresDecimales_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => CuentaAporte.Abrir("APO-01-000001",
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            10.001m, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void PagarDividendo_DejaMovimientoDePago()
    {
        var cuenta = Abrir();
        cuenta.Comprar(10, "CAJERO1");
        cuenta.AcreditarDividendo(25m, "CAJERO1", 2025);

        var monto = cuenta.PagarDividendo("CAJERO1");

        Assert.Equal(25m, monto);
        Assert.Equal(0m, cuenta.ExcedentePorPagar);
        Assert.Contains(cuenta.Movimientos,
            m => m.Tipo == TipoMovimientoAporte.PagoDividendo && m.Total == 25m);
    }

    [Fact]
    public void Aporte_Dividendo_QuedaPorPagar()
    {
        var cuenta = Abrir();
        cuenta.Comprar(10, "CAJERO1");
        cuenta.AcreditarDividendo(25.50m, "GERENTE1", 2025);
        Assert.Equal(25.50m, cuenta.ExcedentePorPagar);
        var pagado = cuenta.PagarDividendo("CAJERO1");
        Assert.Equal(25.50m, pagado);
        Assert.Equal(0m, cuenta.ExcedentePorPagar);
    }

    [Fact]
    public void Abrir_ValidacionesDeContrato_LanzaDomainException()
    {
        var fecha = new DateOnly(2026, 1, 1);
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            CuentaAporte.Abrir("AHO-01-000001", ClienteId, ProductoId, SucursalId, 10m, fecha));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            CuentaAporte.Abrir("APO-01-000001", Guid.Empty, ProductoId, SucursalId, 10m, fecha));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            CuentaAporte.Abrir("APO-01-000001", ClienteId, Guid.Empty, SucursalId, 10m, fecha));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            CuentaAporte.Abrir("APO-01-000001", ClienteId, ProductoId, Guid.Empty, 10m, fecha));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            CuentaAporte.Abrir("APO-01-000001", ClienteId, ProductoId, SucursalId, 0m, fecha));
    }

    [Fact]
    public void OperacionesSobreCerradaYExcedentes_ValidanReglas()
    {
        var cerrada = Abrir();
        cerrada.Cerrar("CAJERO1");
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => cerrada.Comprar(1, "CAJERO1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => cerrada.AcreditarDividendo(5m, "CAJERO1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => cerrada.PagarDividendo("CAJERO1"));

        var conExcedente = Abrir();
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.PagarDividendo("CAJERO1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.AcreditarDividendo(0m, "CAJERO1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.AcreditarDividendo(5.001m, "CAJERO1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.AcreditarDividendo(5m, "   "));

        conExcedente.AcreditarDividendo(5m, "GERENTE1");
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.Cerrar("CAJERO1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.PagarDividendo(""));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => conExcedente.Cerrar(""));
    }
}
