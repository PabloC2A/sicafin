using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Domain;

public sealed class CarteraMejoradaTests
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
    public void AplicarCargo_Cuota_EntraEnAdeudado()
    {
        var credito = CreditoActivo();
        var antes = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        credito.AplicarCargo(Guid.CreateVersion7(), "Seguro desgravamen",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 5.50m, cuotaNumero: 1);

        var despues = credito.TotalAdeudado(new DateOnly(2026, 2, 6));
        Assert.Equal(antes + 5.50m, despues);
    }

    [Fact]
    public void AplicarPagoConCargos_OrdenMoraCargoInteresCapital()
    {
        var credito = CreditoActivo();
        credito.AplicarCargo(Guid.CreateVersion7(), "Desgravamen",
            TipoCargoCredito.SeguroDesgravamen, MomentoCargoCredito.Cuota, 10m, cuotaNumero: 1);

        var fecha = new DateOnly(2026, 2, 16);
        var mora = credito.MoraCuota(credito.Cuotas[0], fecha);
        var cuota = credito.Cuotas[0];
        var total = cuota.Total + mora + 10m;

        var (aCap, aInt, aMor, aCar, sobre) = credito.AplicarPagoConCargos(
            total, fecha, Guid.CreateVersion7(), "CAJERO1");

        Assert.Equal(0, sobre);
        Assert.Equal(mora, aMor);
        Assert.Equal(10m, aCar);
        Assert.Equal(cuota.Interes, aInt);
        Assert.Equal(cuota.Capital, aCap);
    }

    [Fact]
    public void AplicarPagoConCargos_Excedente_QuedaAFavor()
    {
        var credito = CreditoActivo();
        var adeudado = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        var (_, _, _, _, sobre) = credito.AplicarPagoConCargos(
            adeudado + 25m, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1", permiteExcedente: true);

        Assert.Equal(25m, sobre);
        Assert.Equal(25m, credito.SaldoAFavor);
        Assert.Contains(credito.Transacciones, t => t.Tipo == TipoTransaccionCredito.Sobrepago);
    }

    [Fact]
    public void AplicarPago_Estricto_SobrepagoLanza()
    {
        var credito = CreditoActivo();
        var adeudado = credito.TotalAdeudado(new DateOnly(2026, 2, 6));

        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            credito.AplicarPago(adeudado + 1m, new DateOnly(2026, 2, 6), Guid.CreateVersion7(), "CAJERO1"));
    }

    [Fact]
    public void ReversarUltimoPago_ConCargo_DevuelveAbono()
    {
        var credito = CreditoActivo();
        credito.AplicarCargo(Guid.CreateVersion7(), "Cobranza",
            TipoCargoCredito.GastoCobranza, MomentoCargoCredito.Cuota, 8m, cuotaNumero: 1);

        var fecha = new DateOnly(2026, 2, 6);
        var total = credito.Cuotas[0].Total + 8m;
        credito.AplicarPagoConCargos(total, fecha, Guid.CreateVersion7(), "CAJERO1");
        Assert.Equal(EstadoCuota.Pagada, credito.Cuotas[0].Estado);

        credito.ReversarUltimoPago("Prueba", "GERENTE1", fecha);

        Assert.Equal(EstadoCuota.Pendiente, credito.Cuotas[0].Estado);
        Assert.Equal(8m, credito.Cargos[0].Saldo);
    }

    [Fact]
    public void DiasMora_CuentaMayorVencido()
    {
        var credito = CreditoActivo();
        // Cuota 1 vence 2026-02-06.
        Assert.Equal(0, credito.DiasMora(new DateOnly(2026, 2, 6)));
        Assert.Equal(10, credito.DiasMora(new DateOnly(2026, 2, 16)));
    }

    [Fact]
    public void TablaFrancesaConVencimientos_SaltaFeriado()
    {
        var feriado = new DateOnly(2026, 2, 6);
        var lineas = CalculadoraCredito.TablaFrancesaConVencimientos(
            1200m, 12m, 3, new DateOnly(2026, 1, 6),
            fecha => fecha == feriado, trasladar: true);

        Assert.Equal(new DateOnly(2026, 2, 7), lineas[0].Vencimiento);
        // Sin traslado queda en feriado.
        var sin = CalculadoraCredito.TablaFrancesaConVencimientos(
            1200m, 12m, 3, new DateOnly(2026, 1, 6),
            fecha => fecha == feriado, trasladar: false);
        Assert.Equal(feriado, sin[0].Vencimiento);
    }

    [Fact]
    public void CierreContable_BloqueaFechaValor()
    {
        var cierre = CierreContable.Crear(Guid.CreateVersion7(), new DateOnly(2026, 2, 28), "CONTADOR1");
        Assert.True(cierre.Bloquea(new DateOnly(2026, 2, 28)));
        Assert.True(cierre.Bloquea(new DateOnly(2026, 2, 1)));
        Assert.False(cierre.Bloquea(new DateOnly(2026, 3, 1)));
    }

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

    [Fact]
    public void PausaMora_CubreRango()
    {
        var pausa = PausaMora.Crear(Guid.CreateVersion7(),
            new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 10), "Demanda");
        Assert.True(pausa.Cubre(new DateOnly(2026, 2, 5)));
        Assert.False(pausa.Cubre(new DateOnly(2026, 2, 11)));
    }
}
