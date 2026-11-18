using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Devengo diario y abono del interés de una cuenta de ahorro: el interés de cada día cuenta sobre el saldo de cierre de
/// ese día, lo devengado pasa a «interés causado» (250190 en el CUC) y el abono lo paga al saldo.
/// </summary>
public sealed class DevengoInteresTests
{
    private static readonly DateOnly Apertura = new(2026, 1, 1);

    private static CuentaAhorro Cuenta(decimal tasa = 12m) =>
        CuentaAhorro.Abrir("AHO-01-000007", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            tasa, Apertura, usuarioId: "CAJERO1");

    [Fact]
    public void Devengar_CadaDiaCuentaSobreElSaldoDeSuCierre()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");

        // 10 días de 1000 al 12 % con base 365: 3,2877 → se asienta 3,29.
        Assert.Equal(3.29m, cuenta.Devengar(new DateOnly(2026, 1, 11)));
        cuenta.Retirar(500m, new DateOnly(2026, 1, 11), "CAJERO1");

        // Del 12 al 21 de enero el saldo es 500: 10 días de 500 suman 1,6438, y el asiento recoge la diferencia de
        // redondeo acumulada (4,9315 − 3,2877 → 4,93 − 3,29).
        Assert.Equal(1.64m, cuenta.Devengar(new DateOnly(2026, 1, 21)));
        Assert.Equal(new DateOnly(2026, 1, 21), cuenta.FechaUltimoDevengo);
    }

    [Fact]
    public void Devengar_MismoDiaDosVeces_NoDuplicaElInteres()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        var corte = new DateOnly(2026, 1, 11);

        cuenta.Devengar(corte);
        var causado = cuenta.InteresCausado;

        Assert.Equal(0m, cuenta.Devengar(corte));
        Assert.Equal(causado, cuenta.InteresCausado);
    }

    [Fact]
    public void Devengar_SaldoEnSobregiro_NoDevengaNada()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000008", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            12m, Apertura, terminos: SICAFIN.Domain.Productos.TerminosAhorro.Crear(
                permiteSobregiro: true, limiteSobregiro: 500m), usuarioId: "CAJERO1");
        cuenta.Retirar(30m, Apertura, "CAJERO1");

        Assert.Equal(0m, cuenta.Devengar(new DateOnly(2026, 1, 11)));
        Assert.Equal(0m, cuenta.InteresCausado);
    }

    [Fact]
    public void Abonar_PagaElInteresCausadoYLoDejaAlAlCentavo()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        var corte = new DateOnly(2026, 1, 31);

        var asentado = cuenta.Devengar(corte);
        var abono = cuenta.Abonar(corte, corte, "SISTEMA");

        // 1000 al 12 % por 30 días: 9,8630; se asienta 9,86 y el residuo 0,003 queda para el próximo periodo.
        Assert.Equal(9.86m, asentado);
        Assert.NotNull(abono);
        Assert.Equal(9.86m, abono.Monto);
        Assert.Equal(1009.86m, cuenta.Saldo);
        Assert.Equal(corte, cuenta.FechaUltimoInteres);
        // El residuo (≈ 0,0030) no se pierde: lo recoge el siguiente periodo.
        Assert.InRange(cuenta.InteresCausado, 0.0029m, 0.0031m);
    }

    [Fact]
    public void Abonar_SinDevengoHastaElCorte_Lanza()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");

        var ex = Assert.Throws<DomainException>(() => cuenta.Abonar(new DateOnly(2026, 1, 31), new DateOnly(2026, 1, 31), "SISTEMA"));
        Assert.Contains("devengarse hasta el corte", ex.Message);
    }

    [Fact]
    public void Cerrar_ConInteresCausadoSinAbonar_Lanza()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        cuenta.Devengar(new DateOnly(2026, 1, 31));
        cuenta.Retirar(1000m, new DateOnly(2026, 1, 31), "CAJERO1");

        var ex = Assert.Throws<DomainException>(() => cuenta.Cerrar(new DateOnly(2026, 1, 31), "CAJERO1"));
        Assert.Contains("interés causado sin abonar", ex.Message);
    }

    [Fact]
    public void Cerrar_TrasAbonar_SeAcepta()
    {
        var cuenta = Cuenta();
        cuenta.Depositar(1000m, Apertura, "CAJERO1");
        var corte = new DateOnly(2026, 1, 31);
        cuenta.Devengar(corte);
        cuenta.Abonar(corte, corte, "SISTEMA");
        cuenta.Retirar(cuenta.Saldo, corte, "CAJERO1");

        cuenta.Cerrar(corte, "CAJERO1");

        Assert.Equal(SICAFIN.Domain.Ahorros.EstadoCuentaAhorro.Cerrada, cuenta.Estado);
    }

    [Fact]
    public void Devengar_DepositoDeshecho_NoGeneraInteresEnDiasIntermedios()
    {
        var cuenta = Cuenta(tasa: 12m);
        var dep = cuenta.Depositar(1000m, Apertura, "CAJERO1");
        cuenta.Deshacer(dep.Id, Apertura.AddDays(2), "CAJERO1", "Error de digitación");

        Assert.Equal(0m, cuenta.Devengar(Apertura.AddDays(5)));
        Assert.Equal(0m, cuenta.InteresCausado);
    }

    [Fact]
    public void Devengar_BajoElSaldoMinimoParaInteres_NoDevenga()
    {
        var terminos = SICAFIN.Domain.Productos.TerminosAhorro.Crear(saldoMinimoParaInteres: 500m);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000099", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            12m, Apertura, terminos: terminos, usuarioId: "CAJERO1");
        cuenta.Depositar(499.99m, Apertura, "CAJERO1");

        Assert.Equal(0m, cuenta.Devengar(Apertura.AddDays(30)));
        Assert.Equal(0m, cuenta.InteresCausado);
    }

    [Fact]
    public void Devengar_EnSaldoMinimoExactoYDepositoElMismoDiaDeCorte_DevengaIncluyendoEseDia()
    {
        var terminos = SICAFIN.Domain.Productos.TerminosAhorro.Crear(saldoMinimoParaInteres: 500m);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000100", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            12m, Apertura, terminos: terminos, usuarioId: "CAJERO1");
        var diaDeposito = Apertura.AddDays(10);
        cuenta.Depositar(500m, diaDeposito, "CAJERO1");

        // En diaDeposito ya alcanza el mínimo exacto (500 == 500) y FechaValor == dia: devenga ese día (500 * 12 / 36500 = 0.16438 -> 0.16).
        var devengado = cuenta.Devengar(diaDeposito);

        Assert.True(devengado > 0m);
        Assert.True(cuenta.InteresCausado > 0m);
        Assert.Equal(0m, cuenta.Devengar(diaDeposito.AddDays(-1)));
    }
}
