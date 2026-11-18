using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Cuenta abierta a mitad de un periodo de abono: el lote devenga por los días reales de cada saldo, abona solo el periodo
/// cuyo corte ya pasó y deja lo corrido del periodo en curso como interés causado. Nunca un número de días del operador.
/// </summary>
public sealed class EjecutarInteresMensualPorDiasTests
{
    private const decimal DiarioPorMil = 1000m * 12m / 100m / 365m; // 0,32877 por cada día sobre 1.000

    private static async Task<(CuentaAhorro Cuenta, IAsientoRepositorio Asientos)> Correr(DateOnly corrida)
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000077", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 12m, new DateOnly(2026, 9, 22));
        cuenta.Depositar(1000m, cuenta.FechaApertura, "CAJERO1");

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro> { cuenta });
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(corrida);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        var asientos = ContabilidadPruebas.Asientos();
        var guardados = new List<AsientoContable>();
        asientos.AgregarAsync(Arg.Do<AsientoContable>(guardados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new EjecutarInteresMensualHandler(cuentas,
            Substitute.For<IGrupoImpuestoRepositorio>(),
            asientos,
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(),
            Substitute.For<ICierreContableRepositorio>(),
            uow, fecha);
        var r = await handler.Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        Assert.NotEmpty(guardados);
        Assert.All(guardados, a => Assert.True(a.EstaBalanceado));
        if (corrida == new DateOnly(2026, 10, 3))
        {
            Assert.Contains(guardados, a => a.Origen == "AHORRO_DEVENGO" && a.TotalDebe == 2.63m);
            Assert.Contains(guardados, a => a.Origen == "AHORRO_INTERES" && a.TotalDebe == 2.63m);
            Assert.Contains(guardados, a => a.Origen == "AHORRO_DEVENGO" && a.TotalDebe == 0.66m);
        }
        return (cuenta, asientos);
    }

    [Fact]
    public async Task CuentaAbiertaAMitadDePeriodo_AbonaLosDiasRealesDelPeriodoVencido()
    {
        // Abierta el 22/09 con 1.000. Septiembre corta el 30/09: devenga 8 días (23 al 30), no 30 ni 11.
        var (cuenta, _) = await Correr(new DateOnly(2026, 10, 3));

        var interes = cuenta.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.Interes);
        Assert.Equal(Math.Round(8 * DiarioPorMil, 2), interes.Monto); // 2,63
        Assert.Equal(2.63m, interes.Monto);
        Assert.Equal(new DateOnly(2026, 9, 30), cuenta.FechaUltimoInteres);
    }

    [Fact]
    public async Task LosDiasDelPeriodoEnCurso_QuedanCausadosSinAbonarse()
    {
        // La corrida del 03/10 devenga hasta ayer (02/10): 1 y 2 de octubre, sobre el saldo de esos días. Octubre no corta
        // hasta el 31/10, así que eso queda causado y no entra al saldo.
        var (cuenta, _) = await Correr(new DateOnly(2026, 10, 3));

        Assert.Equal(new DateOnly(2026, 10, 2), cuenta.FechaUltimoDevengo);
        Assert.Equal(Math.Round(2 * DiarioPorMil, 2), Math.Round(cuenta.InteresCausado, 2)); // 0,66
        Assert.Equal(1000m + 2.63m, cuenta.Saldo);
        Assert.Single(cuenta.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Interes);
    }

    [Fact]
    public async Task LoDevengadoCuadraConLoAbonadoMasLoCausado()
    {
        var (cuenta, _) = await Correr(new DateOnly(2026, 10, 3));

        var abonado = cuenta.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.Interes).Monto;
        var devengadoTotal = (8 + 2) * DiarioPorMil; // 10 días de 1.000: ni un día más ni uno menos

        Assert.Equal(Math.Round(devengadoTotal, 2), Math.Round(abonado + cuenta.InteresCausado, 2));
    }

    [Fact]
    public async Task VolverACorrerElMismoDia_NoDuplicaElInteres()
    {
        var corrida = new DateOnly(2026, 10, 3);
        var (cuenta, _) = await Correr(corrida);
        var saldo = cuenta.Saldo;
        var causado = cuenta.InteresCausado;
        var movimientos = cuenta.Movimientos.Count;

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro> { cuenta });
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(corrida);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new EjecutarInteresMensualHandler(cuentas, Substitute.For<IGrupoImpuestoRepositorio>(),
            ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.RolesDeAhorroCompletos(), Substitute.For<ICierreContableRepositorio>(), uow, fecha);

        var r = await handler.Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(saldo, cuenta.Saldo);
        Assert.Equal(causado, cuenta.InteresCausado);
        Assert.Equal(movimientos, cuenta.Movimientos.Count);
    }
}
