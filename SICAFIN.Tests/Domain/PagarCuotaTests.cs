using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Domain;

public sealed class PagarCuotaTests_Dominio
{
    private static Credito CreditoActivo()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("GERENTE1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("CAJERO1", new DateOnly(2026, 1, 6));
        return credito;
    }

    [Fact]
    public void AplicarPago_OrdenMoraInteresCapital()
    {
        var credito = CreditoActivo();
        // Cuota 1 vence 2026-02-06; pago 10 días tarde: hay mora.
        var fechaPago = new DateOnly(2026, 2, 16);
        var moraCuota1 = credito.MoraCuota(credito.Cuotas[0], fechaPago);
        Assert.True(moraCuota1 > 0);

        var cuota1Total = credito.Cuotas[0].Total;
        var (aCap, aInt, aMor) = credito.AplicarPago(cuota1Total + moraCuota1, fechaPago,
            Guid.CreateVersion7(), "CAJERO1");

        Assert.Equal(moraCuota1, aMor);
        Assert.Equal(credito.Cuotas[0].Interes, aInt);
        Assert.Equal(credito.Cuotas[0].Capital, aCap);
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);
    }

    [Fact]
    public void AplicarPago_Sobrepago_Lanza()
    {
        var credito = CreditoActivo();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.AplicarPago(99999m, new DateOnly(2026, 2, 6),
                Guid.CreateVersion7(), "CAJERO1"));
    }

    [Fact]
    public void AplicarPago_TodoMarcaPagado()
    {
        var credito = CreditoActivo();
        var total = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        credito.AplicarPago(total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");

        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
        Assert.IsType<SICAFIN.Domain.Creditos.Eventos.CreditoPagado>(
            credito.Eventos.OfType<SICAFIN.Domain.Creditos.Eventos.CreditoPagado>().Single());
    }

    [Fact]
    public void AplicarPago_GuardaDesgloseEnTransaccion()
    {
        var credito = CreditoActivo();
        var fechaPago = new DateOnly(2026, 2, 16);
        var mora = credito.MoraCuota(credito.Cuotas[0], fechaPago);

        credito.AplicarPago(credito.Cuotas[0].Total + mora, fechaPago, Guid.CreateVersion7(), "CAJERO1");

        var pago = credito.Transacciones.Last(t => t.Tipo == TipoTransaccionCredito.Pago);
        Assert.Equal(mora, pago.AMora);
        Assert.Equal(credito.Cuotas[0].Interes, pago.AInteres);
        Assert.Equal(credito.Cuotas[0].Capital, pago.ACapital);
    }

    [Fact]
    public void ReversarUltimoPago_ReabreCuotas()
    {
        var credito = CreditoActivo();
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);

        var reversion = credito.ReversarUltimoPago("Digitación errada", "GERENTE1", new DateOnly(2026, 2, 6));

        Assert.Equal(TipoTransaccionCredito.Reversion, reversion.Tipo);
        Assert.Equal(EstadoCuota.Pendiente, credito.Cuotas[0].Estado);
        Assert.Equal(EstadoCredito.Activo, credito.Estado);
        Assert.IsType<SICAFIN.Domain.Creditos.Eventos.PagoCreditoRevertido>(
            credito.Eventos.OfType<SICAFIN.Domain.Creditos.Eventos.PagoCreditoRevertido>().Single());
    }

    [Fact]
    public void ReversarUltimoPago_SinPagos_Lanza()
    {
        var credito = CreditoActivo();

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.ReversarUltimoPago("X", "GERENTE1", new DateOnly(2026, 2, 6)));
    }

    [Fact]
    public void ReversarUltimoPago_NoUltimo_Lanza()
    {
        var credito = CreditoActivo();
        credito.AplicarPago(credito.Cuotas[0].Total, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1");
        credito.ReversarUltimoPago("Primera reversión", "GERENTE1", new DateOnly(2026, 2, 6));

        // La última entrada ya es la reversión: no hay pago que revertir.
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.ReversarUltimoPago("Otra", "GERENTE1", new DateOnly(2026, 2, 6)));
    }
}
