using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// F-D4 Cartera: garante que amortiza, reestructura con foto histórica,
/// reversión LIFO, provisión inmutable y desglose validado.
/// </summary>
public sealed class FD4CarteraTests
{
    private static Credito CreditoActivo(bool conGarante = false)
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, conGarante,
            1200m, 12, new DateOnly(2026, 1, 5));
        if (conGarante)
            credito.AgregarGarante(Guid.CreateVersion7(), "Juan Pérez", "1712345675", 1200m);
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 7));
        return credito;
    }

    [Fact]
    public void EjecutarGarante_AmortizaDeudaConDesglose()
    {
        var credito = CreditoActivo(conGarante: true);

        var (indice, monto) = credito.EjecutarGarante(0, 500m, "CAJERO1", new DateOnly(2026, 1, 10));

        Assert.Equal(0, indice);
        Assert.Equal(500m, monto);
        Assert.True(credito.SaldoCapital < 1200m);
        Assert.Equal(500m, credito.Garantes[0].MontoEjecutado);
        var cobro = credito.Transacciones.Single(t => t.Tipo == TipoTransaccionCredito.EjecucionGarante);
        Assert.Equal(500m, cobro.Monto);
        Assert.Equal(cobro.Monto - credito.SaldoAFavor,
            cobro.ACapital + cobro.AInteres + cobro.AMora + cobro.ACargo);
    }

    [Fact]
    public void Reestructura_ConservaFotoDePendientes()
    {
        var credito = CreditoActivo();
        var solicitud = SolicitudReestructura.Solicitar(credito.Id, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio de cuota", "OFICIAL1", new DateOnly(2026, 2, 1));
        solicitud.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));

        credito.AplicarReestructura(solicitud, new DateOnly(2026, 2, 3));
        solicitud.MarcarAplicada("GERENTE1");

        Assert.Equal(12, credito.CuotasRetiradas.Count);
        Assert.Equal(18, credito.Cuotas.Count);
        Assert.Equal(1200m, credito.Cuotas.Sum(c => c.Capital));
        Assert.Equal("GERENTE1", solicitud.ModificadoPor);
    }

    [Fact]
    public void Rechazar_SinUsuario_LanzaDominio()
    {
        var solicitud = SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            6, 0, null, "Motivo", "OFICIAL1", new DateOnly(2026, 2, 1));

        Assert.Throws<DomainException>(() => solicitud.Rechazar("Motivo", ""));
    }

    [Fact]
    public void Provision_DobleAsiento_Lanza()
    {
        var provision = ProvisionCartera.Crear(2026, 1, Guid.CreateVersion7(), "A1", 1000m, 1m);

        provision.MarcarAsiento(7);

        Assert.Throws<DomainException>(() => provision.MarcarAsiento(8));
    }

    [Fact]
    public void Desglose_ExcedeMonto_Lanza()
    {
        var tx = new TransaccionCredito(TipoTransaccionCredito.Pago, 100m,
            new DateOnly(2026, 1, 10), "CAJERO1");

        Assert.Throws<DomainException>(() => tx.DefinirDesglose(60m, 50m, 0m, 0m));
    }
}
