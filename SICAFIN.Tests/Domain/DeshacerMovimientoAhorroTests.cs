using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Deshacer un depósito o un retiro: el libro no se reescribe, se registra un renglón de sentido contrario que referencia
/// al original. Solo mientras el interés no lo haya contado, respetando el piso y sin arrastrar cobros de la misma operación.
/// </summary>
public sealed class DeshacerMovimientoAhorroTests
{
    private static readonly DateOnly Apertura = new(2026, 1, 1);
    private static readonly DateOnly Hoy = new(2026, 1, 5);

    private static CuentaAhorro Cuenta() =>
        CuentaAhorro.Abrir("AHO-01-000011", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            12m, Apertura, usuarioId: "CAJERO1");

    [Fact]
    public void Deposito_SeDeshaceConUnRenglonQueLoReferenciaYDejaElSaldoComoAntes()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        var deposito = cuenta.Depositar(200m, Hoy, "CAJERO1");

        var reverso = cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Digitó 200 en vez de 20");

        Assert.Equal(TipoMovimientoAhorro.ReversoDeposito, reverso.Tipo);
        Assert.Equal(deposito.Id, reverso.ReversaMovimientoId);
        Assert.Equal(200m, reverso.Monto);
        Assert.Equal(1000m, cuenta.Saldo);
        Assert.Equal(1000m, reverso.SaldoPosterior);
        Assert.True(cuenta.EstaReversado(deposito.Id));
        Assert.False(cuenta.EstaReversado(reverso.Id));
        // El original no cambia.
        Assert.Equal(200m, deposito.Monto);
        Assert.Equal(1200m, deposito.SaldoPosterior);
        Assert.Equal(3, cuenta.Movimientos.Count);
    }

    [Fact]
    public void Retiro_SeDeshaceYDevuelveElSaldo()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        var retiro = cuenta.Retirar(300m, Hoy, "CAJERO1");

        var reverso = cuenta.Deshacer(retiro.Id, Hoy, "CAJERO1", "Retiro duplicado");

        Assert.Equal(TipoMovimientoAhorro.ReversoRetiro, reverso.Tipo);
        Assert.Equal(1000m, cuenta.Saldo);
    }

    [Fact]
    public void ElMismoMovimiento_NoSeDeshaceDosVeces()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(100m, Hoy, "CAJERO1");
        cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error");

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Otra vez"));

        Assert.Contains("ya fue deshecho", ex.Message);
        Assert.Equal(0m, cuenta.Saldo);
    }

    [Fact]
    public void UnReverso_NoSeDeshace()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(100m, Hoy, "CAJERO1");
        var reverso = cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error");

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(reverso.Id, Hoy, "CAJERO1", "Error del error"));

        Assert.Contains("Solo se deshacen depósitos y retiros", ex.Message);
    }

    [Fact]
    public void UnCargo_NoSeDeshaceComoUnMovimientoDeVentanilla()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(100m, Apertura, "CAJERO1");
        var cargo = cuenta.AplicarCargo(1m, Hoy, "CAJERO1", "Mantenimiento");

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(cargo.Id, Hoy, "CAJERO1", "Error"));

        Assert.Contains("Solo se deshacen depósitos y retiros", ex.Message);
    }

    [Fact]
    public void DeshacerUnDeposito_RespetaElPiso_SiElDineroYaSeRetiro()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(100m, Hoy, "CAJERO1");
        cuenta.Retirar(80m, Hoy, "CAJERO1");

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error"));

        Assert.Contains("Saldo insuficiente", ex.Message);
        Assert.Equal(20m, cuenta.Saldo);
        Assert.False(cuenta.EstaReversado(deposito.Id));
    }

    [Fact]
    public void UnMovimientoQueElInteresYaContó_NoSeDeshace()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(1000m, Apertura, "CAJERO1");
        cuenta.Devengar(new DateOnly(2026, 1, 3)); // el interés ya contó el día de apertura

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error"));

        Assert.Contains("ya cuenta en el interés devengado", ex.Message);
        Assert.Contains("operación compensatoria", ex.Message);
    }

    [Fact]
    public void UnMovimientoDelDiaDeApertura_SiSeDeshaceMientrasNingunDiaSeHayaDevengado()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(1000m, Apertura, "CAJERO1");

        var reverso = cuenta.Deshacer(deposito.Id, Apertura, "CAJERO1", "Error");

        Assert.Equal(0m, reverso.SaldoPosterior);
    }

    [Fact]
    public void UnMovimientoPosteriorAlDevengo_SiSeDeshace()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        cuenta.Devengar(new DateOnly(2026, 1, 4));
        var deposito = cuenta.Depositar(50m, Hoy, "CAJERO1");

        var reverso = cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error");

        Assert.Equal(1000m, reverso.SaldoPosterior);
    }

    [Fact]
    public void UnRetiroConComision_NoSeDeshaceSoloElPrincipal()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        var retiro = cuenta.Retirar(100m, Hoy, "CAJERO1");
        cuenta.AplicarCargo(1m, Hoy, "CAJERO1", "Comisión de retiro", retiro.OperacionId);

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(retiro.Id, Hoy, "CAJERO1", "Error"));

        Assert.Contains("cobró otros conceptos", ex.Message);
    }

    [Fact]
    public void SinMotivo_Rechaza()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(100m, Hoy, "CAJERO1");

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "  "));

        Assert.Contains("motivo", ex.Message);
        Assert.Equal(100m, cuenta.Saldo);
    }

    [Fact]
    public void UnMovimientoAjeno_Rechaza()
    {
        var cuenta = Cuenta();
        var otra = Cuenta();
        var deposito = otra.Depositar(100m, Hoy, "CAJERO1");

        var ex = Assert.Throws<DomainException>(() => cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error"));

        Assert.Contains("no pertenece a esta cuenta", ex.Message);
    }

    [Fact]
    public void UnaCuentaCerrada_NoAdmiteDeshacer()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(100m, Hoy, "CAJERO1");
        cuenta.Retirar(100m, Hoy, "CAJERO1");
        cuenta.Cerrar(Hoy, "CAJERO1");

        Assert.Throws<DomainException>(() => cuenta.Deshacer(deposito.Id, Hoy, "CAJERO1", "Error"));
    }

    [Theory]
    [InlineData(TipoMovimientoAhorro.ReversoDeposito, false)]
    [InlineData(TipoMovimientoAhorro.ReversoRetiro, true)]
    public void ElSignoDelReverso_EsElOpuestoAlDelOriginal(TipoMovimientoAhorro tipo, bool esCredito) =>
        Assert.Equal(esCredito, tipo.EsCredito());

    [Fact]
    public void ElSaldoPosterior_ConDeshacerEnMedio_SigueSiendoLaSumaFirmadaDelLibro()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(500m, Apertura, "CAJERO1");
        var d = cuenta.Depositar(70m, Hoy, "CAJERO1");
        cuenta.Retirar(20m, Hoy, "CAJERO1");
        cuenta.Deshacer(d.Id, Hoy, "CAJERO1", "Error");

        var suma = cuenta.Movimientos.Sum(m => m.Tipo.EsCredito() ? m.Monto : -m.Monto);

        Assert.Equal(suma, cuenta.Saldo);
        Assert.Equal(cuenta.Saldo, cuenta.Movimientos[^1].SaldoPosterior);
    }
}
