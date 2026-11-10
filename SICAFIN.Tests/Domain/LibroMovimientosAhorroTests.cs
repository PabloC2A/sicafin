using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Libro de movimientos de la cuenta: cada renglón guarda el saldo corriente que dejó,
/// la parte de sobregiro que tocó y la operación a la que pertenece. Ningún débito deja la cuenta por debajo del piso que
/// fijan su saldo mínimo requerido y su sobregiro permitido, y un movimiento rechazado no deja rastro.
/// </summary>
public sealed class LibroMovimientosAhorroTests
{
    private static readonly DateOnly Activacion = new(2026, 3, 12);

    private static CuentaAhorro Activa(TerminosAhorro? terminos = null) =>
        CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            2.5m, Activacion, terminos: terminos, usuarioId: "CAJERO1");

    /// <summary>El interés sale del devengo real, como en el lote: devenga hasta el corte y abona lo causado.</summary>
    private static MovimientoAhorro? Interes(CuentaAhorro cuenta, DateOnly corte)
    {
        cuenta.Devengar(corte);
        return cuenta.Abonar(corte, corte, "SISTEMA");
    }

    private static TerminosAhorro ConSobregiro(decimal limite) =>
        TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: limite);

    private static TerminosAhorro ConSaldoMinimo(decimal minimo) =>
        TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: minimo);

    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    [Fact]
    public void SaldoCorriente_SeFijaEnCadaRenglonYSumaLasOperaciones()
    {
        var cuenta = Activa();

        var deposito = cuenta.Depositar(100m, Activacion, "CAJERO1");
        // 100 × 2,5 % / 365 = 0,0068 al día: se abona 0,01 (el redondeo del día).
        var interes = Interes(cuenta, Activacion.AddDays(1))!;
        var retiro = cuenta.Retirar(30m, Activacion.AddDays(1), "CAJERO1");
        var cargo = cuenta.AplicarCargo(2.50m, Activacion.AddDays(1), "CAJERO1", "Mantenimiento");
        var retencion = cuenta.AplicarRetencion(0.50m, Activacion.AddDays(1), "SISTEMA");

        Assert.Equal(100m, deposito.SaldoPosterior);
        Assert.Equal(100.01m, interes.SaldoPosterior);
        Assert.Equal(70.01m, retiro.SaldoPosterior);
        Assert.Equal(67.51m, cargo.SaldoPosterior);
        Assert.Equal(67.01m, retencion.SaldoPosterior);
        Assert.Equal(67.01m, cuenta.Saldo);
        Assert.Equal(cuenta.Saldo, cuenta.Movimientos[^1].SaldoPosterior);
        Assert.All(cuenta.Movimientos, m => Assert.Equal(0m, m.MontoSobregiro));
    }

    [Fact]
    public void Sobregiro_SeAbreAlDebitarYSeRepagaAlAbonar()
    {
        var cuenta = Activa(ConSobregiro(500m));
        cuenta.Depositar(100m, Activacion, "CAJERO1");

        var sobregiro = cuenta.Retirar(150m, Activacion, "CAJERO1");
        Assert.Equal(-50m, sobregiro.SaldoPosterior);
        Assert.Equal(50m, sobregiro.MontoSobregiro);

        var repaga = cuenta.Depositar(80m, Activacion, "CAJERO1");
        Assert.Equal(30m, repaga.SaldoPosterior);
        Assert.Equal(50m, repaga.MontoSobregiro);

        var sobra = cuenta.Depositar(30m, Activacion, "CAJERO1");
        Assert.Equal(60m, sobra.SaldoPosterior);
        Assert.Equal(0m, sobra.MontoSobregiro);
    }

    [Fact]
    public void Sobregiro_UnDebitoConSaldoNegativoEsTodoSobregiro()
    {
        var cuenta = Activa(ConSobregiro(500m));

        var primero = cuenta.Retirar(30m, Activacion, "CAJERO1");
        var segundo = cuenta.AplicarCargo(20m, Activacion, "CAJERO1");

        Assert.Equal(30m, primero.MontoSobregiro);
        Assert.Equal(-50m, segundo.SaldoPosterior);
        Assert.Equal(20m, segundo.MontoSobregiro);
    }

    [Fact]
    public void Sobregiro_NoDevengaNiAbonaInteres()
    {
        var cuenta = Activa(ConSobregiro(500m));
        cuenta.Retirar(30m, Activacion, "CAJERO1");

        Assert.Equal(0m, cuenta.Devengar(Activacion.AddDays(1)));
        Assert.Null(cuenta.Abonar(Activacion.AddDays(1), Activacion.AddDays(1), "SISTEMA"));
        Assert.Equal(-30m, cuenta.Saldo);
    }

    [Fact]
    public void Piso_SinSobregiroNiSaldoMinimo_NoSePuedeRetirarPorDebajoDeCero()
    {
        var cuenta = Activa();
        cuenta.Depositar(20m, Activacion, "CAJERO1");

        Assert.Equal(0m, cuenta.Piso);
        Assert.Equal(20m, cuenta.SaldoDisponible);
        Assert.Contains("Saldo insuficiente para el retiro", Mensaje(() => cuenta.Retirar(25m, Activacion, "CAJERO1")));
        Assert.Equal(20m, cuenta.Saldo);
    }

    [Fact]
    public void SaldoMinimoRequerido_NoSePuedeRetirarPorDebajoDeEl()
    {
        var cuenta = Activa(ConSaldoMinimo(100m));
        cuenta.Depositar(150m, Activacion, "CAJERO1");

        Assert.Contains("Saldo insuficiente para el retiro", Mensaje(() => cuenta.Retirar(60m, Activacion, "CAJERO1")));
        Assert.Equal(150m, cuenta.Saldo);

        var justo = cuenta.Retirar(50m, Activacion, "CAJERO1");
        Assert.Equal(100m, justo.SaldoPosterior);
    }

    [Fact]
    public void Piso_RestaElSobregiroPermitidoAlSaldoMinimo()
    {
        var cuenta = Activa(TerminosAhorro.Crear(exigeSaldoMinimo: true, saldoMinimoRequerido: 100m,
            permiteSobregiro: true, limiteSobregiro: 50m));
        cuenta.Depositar(200m, Activacion, "CAJERO1");

        Assert.Equal(50m, cuenta.Piso);
        Assert.Equal(150m, cuenta.SaldoDisponible);

        cuenta.Retirar(150m, Activacion, "CAJERO1");
        Assert.Equal(50m, cuenta.Saldo);
        Assert.Equal(0m, cuenta.SaldoDisponible);
        Assert.Contains("Saldo insuficiente", Mensaje(() => cuenta.Retirar(0.01m, Activacion, "CAJERO1")));
    }

    [Fact]
    public void SaldoDisponible_ConSobregiro_SumaElLimiteAlSaldo()
    {
        var cuenta = Activa(ConSobregiro(500m));
        cuenta.Depositar(100m, Activacion, "CAJERO1");

        Assert.Equal(-500m, cuenta.Piso);
        Assert.Equal(600m, cuenta.SaldoDisponible);
        cuenta.Retirar(600m, Activacion, "CAJERO1");
        Assert.Equal(-500m, cuenta.Saldo);
        Assert.Contains("Saldo insuficiente", Mensaje(() => cuenta.Retirar(0.01m, Activacion, "CAJERO1")));
    }

    [Fact]
    public void CargosYRetenciones_TambienRespetanElPiso()
    {
        var cuenta = Activa(ConSaldoMinimo(100m));
        cuenta.Depositar(105m, Activacion, "CAJERO1");

        Assert.Contains("Saldo insuficiente para el cargo",
            Mensaje(() => cuenta.AplicarCargo(6m, Activacion, "CAJERO1")));
        Assert.Contains("Saldo insuficiente para la retención",
            Mensaje(() => cuenta.AplicarRetencion(6m, Activacion, "SISTEMA")));
        Assert.Equal(105m, cuenta.Saldo);

        cuenta.AplicarCargo(5m, Activacion, "CAJERO1");
        Assert.Equal(100m, cuenta.Saldo);
    }

    [Fact]
    public void Fecha_NoPuedeSerAnteriorALaActivacion()
    {
        var cuenta = Activa();

        Assert.Contains("anterior a la activación",
            Mensaje(() => cuenta.Depositar(10m, Activacion.AddDays(-1), "CAJERO1")));
        Assert.Empty(cuenta.Movimientos);
    }

    [Fact]
    public void Fecha_NoPuedeRetrocederRespectoAlUltimoMovimiento()
    {
        var cuenta = Activa();
        cuenta.Depositar(10m, Activacion.AddDays(3), "CAJERO1");

        Assert.Contains("anterior al último movimiento",
            Mensaje(() => cuenta.Depositar(10m, Activacion.AddDays(2), "CAJERO1")));

        Assert.Single(cuenta.Movimientos);
        Assert.Equal(10m, cuenta.Saldo);
        Assert.Equal(Activacion, cuenta.FechaUltimoInteres);
    }

    [Fact]
    public void Fecha_SeCompara_ConElUltimoMovimientoNoConElPrimero()
    {
        // Con dos renglones en fechas distintas, la frontera es la del más reciente: un tercer movimiento entre ambas
        // fechas se rechaza aunque sea posterior al primero.
        var cuenta = Activa();
        cuenta.Depositar(10m, Activacion.AddDays(3), "CAJERO1");
        cuenta.Depositar(10m, Activacion.AddDays(5), "CAJERO1");

        Assert.Contains("anterior al último movimiento",
            Mensaje(() => cuenta.Depositar(10m, Activacion.AddDays(4), "CAJERO1")));
        Assert.Equal(Activacion.AddDays(5), cuenta.FechaUltimoMovimiento);
    }

    [Fact]
    public void Fecha_MismoDiaQueElUltimoMovimiento_SeAdmite()
    {
        var cuenta = Activa();
        cuenta.Depositar(10m, Activacion.AddDays(3), "CAJERO1");
        cuenta.Retirar(4m, Activacion.AddDays(3), "CAJERO1");

        Assert.Equal(6m, cuenta.Saldo);
        Assert.Equal(Activacion.AddDays(3), cuenta.FechaUltimoMovimiento);
    }

    [Fact]
    public void Interes_AvanzaElCorte_YNoSeCapitalizaDosVecesElMismoPeriodo()
    {
        var cuenta = Activa();
        cuenta.Depositar(100m, Activacion, "CAJERO1");

        var interes = Interes(cuenta, Activacion.AddDays(1))!;

        Assert.Equal(Activacion.AddDays(1), interes.FechaValor);
        Assert.Equal(Activacion.AddDays(1), cuenta.FechaUltimoInteres);
        Assert.Contains("posterior al último interés",
            Mensaje(() => cuenta.Abonar(Activacion.AddDays(1), Activacion.AddDays(1), "SISTEMA")));
        Assert.Equal(100m + interes.Monto, cuenta.Saldo);
    }

    [Fact]
    public void CadaMovimiento_TieneSuPropiaOperacionYSuPropioId()
    {
        var cuenta = Activa();

        var primero = cuenta.Depositar(10m, Activacion, "CAJERO1");
        var segundo = cuenta.Depositar(10m, Activacion, "CAJERO1");

        Assert.NotNull(primero.OperacionId);
        Assert.NotEqual(Guid.Empty, primero.OperacionId!.Value);
        Assert.NotEqual(primero.OperacionId, segundo.OperacionId);
        Assert.NotEqual(primero.Id, segundo.Id);
    }

    [Fact]
    public void UnDebitoRechazado_NoDejaRenglonNiMueveElSaldo()
    {
        var cuenta = Activa();
        cuenta.Depositar(20m, Activacion, "CAJERO1");
        var renglones = cuenta.Movimientos.Count;

        Assert.Throws<DomainException>(() => cuenta.Retirar(25m, Activacion, "CAJERO1"));

        Assert.Equal(renglones, cuenta.Movimientos.Count);
        Assert.Equal(20m, cuenta.Saldo);
    }

    [Fact]
    public void UnRenglonAsentado_NoCambiaCuandoLaCuentaSigueOperando()
    {
        var cuenta = Activa(ConSobregiro(500m));
        var primero = cuenta.Depositar(100m, Activacion, "CAJERO1");

        cuenta.Retirar(150m, Activacion, "CAJERO1");
        cuenta.Depositar(80m, Activacion, "CAJERO1");

        Assert.Equal(100m, primero.SaldoPosterior);
        Assert.Equal(0m, primero.MontoSobregiro);
    }

    [Theory]
    [InlineData(TipoMovimientoAhorro.Deposito, true)]
    [InlineData(TipoMovimientoAhorro.Interes, true)]
    [InlineData(TipoMovimientoAhorro.Retiro, false)]
    [InlineData(TipoMovimientoAhorro.Cargo, false)]
    [InlineData(TipoMovimientoAhorro.Retencion, false)]
    public void EsCredito_SumaDepositoEInteres_YRestaElResto(TipoMovimientoAhorro tipo, bool credito) =>
        Assert.Equal(credito, tipo.EsCredito());

    [Fact]
    public void EsCredito_TieneSignoParaTodoTipoDelEnum()
    {
        // Un tipo nuevo sin signo debe romper aquí, no calcular un saldo con un lado inventado.
        foreach (var tipo in Enum.GetValues<TipoMovimientoAhorro>())
            _ = tipo.EsCredito();
    }

    [Fact]
    public void Invariante_ElSaldoEsLaSumaFirmadaYNuncaPasaElPiso()
    {
        // Secuencia determinista de operaciones aleatorias, con fechas que avanzan sin retroceder. Cada paso prueba que
        // el libro siga cuadrando: el saldo es la suma firmada de los renglones y ningún débito deja la cuenta debajo del
        // piso ni del sobregiro permitido.
        var terminos = TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 200m,
            exigeSaldoMinimo: true, saldoMinimoRequerido: 20m);
        var cuenta = Activa(terminos);
        var azar = new Random(20261011);
        var esperado = 0m;
        var rechazos = 0;
        var fecha = Activacion;

        for (var paso = 0; paso < 400; paso++)
        {
            if (azar.Next(3) == 0)
                fecha = fecha.AddDays(1);

            var monto = Math.Round(azar.Next(1, 30000) / 100m, 2);
            try
            {
                switch (azar.Next(5))
                {
                    case 0:
                        cuenta.Depositar(monto, fecha, "CAJERO1");
                        esperado += monto;
                        break;
                    case 1:
                        cuenta.Retirar(monto, fecha, "CAJERO1");
                        esperado -= monto;
                        break;
                    case 2:
                        cuenta.AplicarCargo(monto, fecha, "CAJERO1");
                        esperado -= monto;
                        break;
                    case 3:
                        cuenta.AplicarRetencion(monto, fecha, "SISTEMA");
                        esperado -= monto;
                        break;
                    default:
                        esperado += Interes(cuenta, fecha)?.Monto ?? 0m;
                        break;
                }
            }
            catch (DomainException)
            {
                rechazos++;
            }

            Assert.Equal(esperado, cuenta.Saldo);
            Assert.True(cuenta.Saldo >= cuenta.Piso, $"El saldo {cuenta.Saldo} quedó debajo del piso {cuenta.Piso}.");
        }

        var previo = 0m;
        foreach (var renglon in cuenta.Movimientos)
        {
            var credito = renglon.Tipo is TipoMovimientoAhorro.Deposito or TipoMovimientoAhorro.Interes;
            Assert.Equal(previo + (credito ? renglon.Monto : -renglon.Monto), renglon.SaldoPosterior);
            Assert.InRange(renglon.MontoSobregiro, 0m, renglon.Monto);
            previo = renglon.SaldoPosterior;
        }

        Assert.Equal(cuenta.Saldo, previo);
        Assert.True(rechazos > 0, "La secuencia debió probar al menos un rechazo.");
        Assert.Contains(cuenta.Movimientos, m => m.MontoSobregiro > 0);
    }
}
