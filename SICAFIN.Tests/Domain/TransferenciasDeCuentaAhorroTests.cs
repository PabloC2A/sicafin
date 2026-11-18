using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Los dos lados de una transferencia entre cuentas de ahorro. La salida sigue las reglas de un retiro (piso, fondos
/// retenidos, bloqueo de débitos y de plazo) y la entrada las de un depósito (bloqueo de créditos); ninguna usa caja, y un
/// depósito a plazo no transfiere.
/// </summary>
public sealed class TransferenciasDeCuentaAhorroTests
{
    private static readonly DateOnly Dia = new(2026, 10, 14);
    private static int _secuencia = 800;

    private static CuentaAhorro Cuenta(decimal saldo = 1000m, TerminosAhorro? terminos = null, int? plazoDias = null)
    {
        var cuenta = CuentaAhorro.Abrir($"AHO-01-{Interlocked.Increment(ref _secuencia):000000}", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 12m, Dia, plazoDias: plazoDias, terminos: terminos);
        if (saldo > 0)
            cuenta.Depositar(saldo, Dia, "CAJERO1");
        return cuenta;
    }

    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    [Fact]
    public void LaSalidaYLaEntrada_MuevenElSaldoYComparten_LaOperacion()
    {
        var origen = Cuenta();
        var destino = Cuenta(saldo: 0m);
        var operacion = Guid.CreateVersion7();

        var salida = origen.TransferirSalida(300m, Dia, "CAJERO1", operacion, "Transferencia a destino");
        var entrada = destino.RecibirTransferencia(300m, Dia, "CAJERO1", operacion, "Transferencia de origen");

        Assert.Equal(700m, origen.Saldo);
        Assert.Equal(300m, destino.Saldo);
        Assert.Equal(TipoMovimientoAhorro.TransferenciaSalida, salida.Tipo);
        Assert.Equal(TipoMovimientoAhorro.TransferenciaEntrada, entrada.Tipo);
        Assert.Equal(operacion, salida.OperacionId);
        Assert.Equal(operacion, entrada.OperacionId);
        Assert.Null(salida.TurnoId);
        Assert.Null(entrada.MedioPagoId);
    }

    [Fact]
    public void LaSalida_NoPuedeDejarLaCuentaBajoElPiso()
    {
        var origen = Cuenta(saldo: 100m, terminos: TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 20m));

        Assert.Contains("Saldo insuficiente para la transferencia",
            Mensaje(() => origen.TransferirSalida(81m, Dia, "CAJERO1", Guid.CreateVersion7())));
        origen.TransferirSalida(80m, Dia, "CAJERO1", Guid.CreateVersion7());
        Assert.Equal(20m, origen.Saldo);
    }

    [Fact]
    public void LaSalida_NoPuedeUsarLosFondosRetenidos()
    {
        var origen = Cuenta();
        origen.RetenerFondos(400m, "Garantía", gravamen: false, Dia, "GERENTE1");

        Assert.Contains($"fondos retenidos {400m.ToString("N2", System.Globalization.CultureInfo.CurrentCulture)}",
            Mensaje(() => origen.TransferirSalida(601m, Dia, "CAJERO1", Guid.CreateVersion7())));
        origen.TransferirSalida(600m, Dia, "CAJERO1", Guid.CreateVersion7());
    }

    [Fact]
    public void LaSalida_LaFrenaElBloqueoDeDebitos_YLaEntradaElDeCreditos()
    {
        var origen = Cuenta();
        var destino = Cuenta();
        origen.Bloquear(AlcanceDeBloqueo.Debitos, "Embargo", "GERENTE1");
        destino.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", "GERENTE1");

        Assert.Contains("débitos bloqueados (Embargo)",
            Mensaje(() => origen.TransferirSalida(10m, Dia, "CAJERO1", Guid.CreateVersion7())));
        Assert.Contains("créditos bloqueados (Orden)",
            Mensaje(() => destino.RecibirTransferencia(10m, Dia, "CAJERO1", Guid.CreateVersion7())));
    }

    [Fact]
    public void LaEntrada_NoLaFrenaElBloqueoDeDebitos_NiLaSalidaElDeCreditos()
    {
        var origen = Cuenta();
        var destino = Cuenta();
        origen.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", "GERENTE1");
        destino.Bloquear(AlcanceDeBloqueo.Debitos, "Embargo", "GERENTE1");

        origen.TransferirSalida(10m, Dia, "CAJERO1", Guid.CreateVersion7());
        destino.RecibirTransferencia(10m, Dia, "CAJERO1", Guid.CreateVersion7());
    }

    [Fact]
    public void LaSalida_RespetaElBloqueoDePlazoDelProducto()
    {
        var origen = Cuenta(terminos: TerminosAhorro.Crear(bloqueoFrecuencia: 30, bloqueoUnidad: UnidadBloqueo.Dias));

        Assert.Contains("no admite retiros hasta",
            Mensaje(() => origen.TransferirSalida(10m, Dia, "CAJERO1", Guid.CreateVersion7())));
    }

    [Fact]
    public void UnDepositoAPlazo_NoTransfiereNiRecibe()
    {
        var plazo = Cuenta(plazoDias: 30);
        var vista = Cuenta();

        Assert.Contains("depósito a plazo: no admite transferencias",
            Mensaje(() => plazo.TransferirSalida(10m, Dia.AddDays(40), "CAJERO1", Guid.CreateVersion7())));
        Assert.Contains("depósito a plazo: no admite transferencias",
            Mensaje(() => plazo.RecibirTransferencia(10m, Dia, "CAJERO1", Guid.CreateVersion7())));
        Assert.Equal(1000m, vista.Saldo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ElMontoDebeSerPositivo(int monto)
    {
        var origen = Cuenta();

        Assert.Contains("mayor a cero",
            Mensaje(() => origen.TransferirSalida(monto, Dia, "CAJERO1", Guid.CreateVersion7())));
    }

    [Fact]
    public void ElMontoAdmiteSoloDosDecimales()
    {
        var origen = Cuenta();

        Assert.Contains("2 decimales",
            Mensaje(() => origen.TransferirSalida(1.005m, Dia, "CAJERO1", Guid.CreateVersion7())));
    }

    [Fact]
    public void UnaCuentaQueNoEstaActiva_NoTransfiere()
    {
        var solicitada = CuentaAhorro.Solicitar("AHO-01-000899", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Dia);

        Assert.Contains("pendiente de aprobación",
            Mensaje(() => solicitada.RecibirTransferencia(10m, Dia, "CAJERO1", Guid.CreateVersion7())));
    }

    [Fact]
    public void UnaTransferencia_NoSeDeshaceNiSeAjustaPorUnSoloLado()
    {
        var origen = Cuenta();
        var salida = origen.TransferirSalida(10m, Dia, "CAJERO1", Guid.CreateVersion7());

        Assert.Contains("Una transferencia no se deshace por un solo lado",
            Mensaje(() => origen.Deshacer(salida.Id, Dia, "CAJERO1", "Error")));
        Assert.Equal(990m, origen.Saldo);
    }

    [Fact]
    public void LaSalidaNoLaDetieneElInteresNiLaRetencionDeImpuesto()
    {
        // El interés y su retención son del sistema: la transferencia no cambia cómo se abonan.
        var origen = Cuenta();
        origen.TransferirSalida(100m, Dia, "CAJERO1", Guid.CreateVersion7());

        origen.Devengar(Dia.AddDays(5));
        var interes = origen.Abonar(Dia.AddDays(5), Dia.AddDays(5), "SISTEMA");

        Assert.NotNull(interes);
    }
}
