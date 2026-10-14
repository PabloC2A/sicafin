using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Inactividad de la cuenta de ahorro: de qué día cuentan los días sin movimiento, las transiciones inactiva → dormida →
/// abandonada, qué la devuelve a normal y el abandono (el saldo pasa al pasivo por cuentas inactivas y la cuenta se cierra).
/// También retirar el saldo al cerrar y acreditar un dividendo.
/// </summary>
public sealed class ActividadDeCuentaAhorroTests
{
    private static readonly DateOnly Apertura = new(2026, 1, 10);
    private static int _secuencia = 1000;

    private static CuentaAhorro Cuenta(decimal saldo = 500m, TerminosAhorro? terminos = null, int? plazoDias = null)
    {
        var cuenta = CuentaAhorro.Abrir($"AHO-01-{Interlocked.Increment(ref _secuencia):000000}", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 12m, Apertura, plazoDias: plazoDias, terminos: terminos);
        if (saldo > 0)
            cuenta.Depositar(saldo, Apertura, "CAJERO1");
        return cuenta;
    }

    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    private static CuentaAhorro Dormida(decimal saldo = 500m)
    {
        var cuenta = Cuenta(saldo);
        cuenta.MarcarInactiva();
        cuenta.MarcarDormida();
        return cuenta;
    }

    // ---- Última actividad ------------------------------------------------------------------------

    [Fact]
    public void SinMovimientos_LaUltimaActividadEsLaActivacion()
    {
        var cuenta = Cuenta(saldo: 0m);

        Assert.Equal(Apertura, cuenta.FechaUltimaActividad);
        Assert.Equal(ActividadDeCuenta.Normal, cuenta.Actividad);
    }

    [Fact]
    public void CuentanElDepositoElRetiroYLasTransferencias()
    {
        var cuenta = Cuenta();
        cuenta.Retirar(10m, Apertura.AddDays(5), "CAJERO1");
        Assert.Equal(Apertura.AddDays(5), cuenta.FechaUltimaActividad);

        cuenta.TransferirSalida(10m, Apertura.AddDays(9), "CAJERO1", Guid.CreateVersion7());
        Assert.Equal(Apertura.AddDays(9), cuenta.FechaUltimaActividad);

        cuenta.RecibirTransferencia(10m, Apertura.AddDays(12), "CAJERO1", Guid.CreateVersion7());
        Assert.Equal(Apertura.AddDays(12), cuenta.FechaUltimaActividad);
    }

    [Fact]
    public void ElInteresLosCargosYLosDividendosNoCuentanComoActividad()
    {
        var cuenta = Cuenta();
        cuenta.Devengar(Apertura.AddDays(20));
        cuenta.Abonar(Apertura.AddDays(20), Apertura.AddDays(20), "SISTEMA");
        cuenta.AplicarCargo(1m, Apertura.AddDays(21), "SISTEMA", "Mantenimiento");
        cuenta.AcreditarDividendo(5m, Apertura.AddDays(22), "GERENTE1", Guid.CreateVersion7());

        Assert.Equal(Apertura, cuenta.FechaUltimaActividad);
    }

    [Fact]
    public void UnMovimientoDeshecho_NoCuentaComoActividad()
    {
        var cuenta = Cuenta();
        var deposito = cuenta.Depositar(50m, Apertura.AddDays(3), "CAJERO1");
        cuenta.Deshacer(deposito.Id, Apertura.AddDays(3), "CAJERO1", "Error");

        Assert.Equal(Apertura, cuenta.FechaUltimaActividad);
    }

    // ---- Transiciones --------------------------------------------------------------------------------

    [Fact]
    public void InactivaDormidaYAbandonada_SigueEseOrden()
    {
        var cuenta = Cuenta();

        Assert.Contains("no está inactiva", Mensaje(cuenta.MarcarDormida));
        Assert.Contains("no está dormida", Mensaje(() => cuenta.Abandonar(Apertura.AddDays(400), "SISTEMA")));

        cuenta.MarcarInactiva();
        Assert.Equal(ActividadDeCuenta.Inactiva, cuenta.Actividad);
        Assert.Contains("ya no está en actividad normal", Mensaje(cuenta.MarcarInactiva));

        cuenta.MarcarDormida();
        Assert.Equal(ActividadDeCuenta.Dormida, cuenta.Actividad);
    }

    [Theory]
    [InlineData(0)] // depósito
    [InlineData(1)] // retiro
    [InlineData(2)] // transferencia de salida
    [InlineData(3)] // transferencia de entrada
    [InlineData(4)] // dividendo
    public void UnaOperacionDelSocio_DevuelveLaCuentaANormal(int operacion)
    {
        var cuenta = Dormida();
        var dia = Apertura.AddDays(200);

        _ = operacion switch
        {
            0 => cuenta.Depositar(10m, dia, "CAJERO1"),
            1 => cuenta.Retirar(10m, dia, "CAJERO1"),
            2 => cuenta.TransferirSalida(10m, dia, "CAJERO1", Guid.CreateVersion7()),
            3 => cuenta.RecibirTransferencia(10m, dia, "CAJERO1", Guid.CreateVersion7()),
            _ => cuenta.AcreditarDividendo(10m, dia, "GERENTE1", Guid.CreateVersion7())
        };

        Assert.Equal(ActividadDeCuenta.Normal, cuenta.Actividad);
    }

    [Fact]
    public void ElInteres_NoDevuelveLaCuentaANormal()
    {
        var cuenta = Dormida();

        cuenta.Devengar(Apertura.AddDays(100));
        cuenta.Abonar(Apertura.AddDays(100), Apertura.AddDays(100), "SISTEMA");

        Assert.Equal(ActividadDeCuenta.Dormida, cuenta.Actividad);
    }

    // ---- Abandono -------------------------------------------------------------------------------------

    [Fact]
    public void Abandonar_EntregaTodoElSaldoYCierraLaCuenta()
    {
        var cuenta = Dormida(saldo: 320m);
        var dia = Apertura.AddDays(400);

        var movimiento = cuenta.Abandonar(dia, "SISTEMA");

        Assert.NotNull(movimiento);
        Assert.Equal(TipoMovimientoAhorro.Abandono, movimiento.Tipo);
        Assert.Equal(320m, movimiento.Monto);
        Assert.Equal(0m, cuenta.Saldo);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
        Assert.Equal(ActividadDeCuenta.Abandonada, cuenta.Actividad);
        Assert.Equal(dia, cuenta.FechaCierre);
        Assert.Equal("SISTEMA", cuenta.CerradaPor);
        Assert.Contains("abandonada", cuenta.MotivoCierre);
    }

    [Fact]
    public void Abandonar_UnaCuentaSinSaldo_LaCierraSinMovimiento()
    {
        var cuenta = Dormida(saldo: 0m);

        var movimiento = cuenta.Abandonar(Apertura.AddDays(400), "SISTEMA");

        Assert.Null(movimiento);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
    }

    [Fact]
    public void Abandonar_NoLimitaElSaldoMinimoRequerido()
    {
        var cuenta = Cuenta(500m, TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 50m));
        cuenta.MarcarInactiva();
        cuenta.MarcarDormida();

        cuenta.Abandonar(Apertura.AddDays(400), "SISTEMA");

        Assert.Equal(0m, cuenta.Saldo);
    }

    [Fact]
    public void Abandonar_ConFondosRetenidos_OConInteresSinAbonar_SeRechaza()
    {
        var retenida = Cuenta();
        var retencion = retenida.RetenerFondos(100m, "Garantía", gravamen: false, Apertura, "GERENTE1");
        retenida.MarcarInactiva();
        retenida.MarcarDormida();
        Assert.Contains("no puede abandonarse", Mensaje(() => retenida.Abandonar(Apertura.AddDays(400), "SISTEMA")));
        retenida.LiberarFondos(retencion.Id, Apertura, "GERENTE1");

        var conInteres = Dormida();
        conInteres.Devengar(Apertura.AddDays(100));
        Assert.Contains("interés causado sin abonar",
            Mensaje(() => conInteres.Abandonar(Apertura.AddDays(100), "SISTEMA")));
    }

    [Fact]
    public void Abandonar_UnaCuentaEnSobregiro_SeRechaza()
    {
        var cuenta = Cuenta(50m, TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m));
        cuenta.Retirar(80m, Apertura, "CAJERO1");
        cuenta.MarcarInactiva();
        cuenta.MarcarDormida();

        Assert.Contains("sobregiro", Mensaje(() => cuenta.Abandonar(Apertura.AddDays(400), "SISTEMA")));
    }

    // ---- Retirar el saldo al cerrar ---------------------------------------------------------------

    [Fact]
    public void RetirarSaldoParaCerrar_SaleTodoSinElSaldoMinimo_YLuegoSeCierra()
    {
        var cuenta = Cuenta(500m, TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 50m));
        var dia = Apertura.AddDays(10);

        var retiro = cuenta.RetirarSaldoParaCerrar(dia, "CAJERO1");
        cuenta.Cerrar(dia, "CAJERO1");

        Assert.Equal(500m, retiro.Monto);
        Assert.Equal(TipoMovimientoAhorro.Retiro, retiro.Tipo);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, cuenta.Estado);
    }

    [Fact]
    public void RetirarSaldoParaCerrar_RespetaFondosRetenidosBloqueoYSinSaldo()
    {
        var retenida = Cuenta();
        retenida.RetenerFondos(100m, "Garantía", gravamen: false, Apertura, "GERENTE1");
        Assert.Contains("fondos retenidos", Mensaje(() => retenida.RetirarSaldoParaCerrar(Apertura, "CAJERO1")));

        var bloqueada = Cuenta();
        bloqueada.Bloquear(AlcanceDeBloqueo.Debitos, "Embargo", "GERENTE1");
        Assert.Contains("débitos bloqueados", Mensaje(() => bloqueada.RetirarSaldoParaCerrar(Apertura, "CAJERO1")));

        var vacia = Cuenta(saldo: 0m);
        Assert.Contains("no tiene saldo", Mensaje(() => vacia.RetirarSaldoParaCerrar(Apertura, "CAJERO1")));
    }

    // ---- Dividendo --------------------------------------------------------------------------------

    [Fact]
    public void AcreditarDividendo_SumaAlSaldo_ConSuTipo_YFrenaElBloqueoDeCreditos()
    {
        var cuenta = Cuenta();
        var operacion = Guid.CreateVersion7();

        var movimiento = cuenta.AcreditarDividendo(25.50m, Apertura, "GERENTE1", operacion, "Excedente 2025");

        Assert.Equal(TipoMovimientoAhorro.Dividendo, movimiento.Tipo);
        Assert.Equal(operacion, movimiento.OperacionId);
        Assert.Equal(525.50m, cuenta.Saldo);

        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Orden", "GERENTE1");
        Assert.Contains("créditos bloqueados",
            Mensaje(() => cuenta.AcreditarDividendo(1m, Apertura, "GERENTE1", Guid.CreateVersion7())));
    }

    [Fact]
    public void UnDividendo_NoSeDeshace()
    {
        var cuenta = Cuenta();
        var dividendo = cuenta.AcreditarDividendo(10m, Apertura, "GERENTE1", Guid.CreateVersion7());

        Assert.Contains("Solo se deshacen depósitos y retiros",
            Mensaje(() => cuenta.Deshacer(dividendo.Id, Apertura, "CAJERO1", "Error")));
    }
}
