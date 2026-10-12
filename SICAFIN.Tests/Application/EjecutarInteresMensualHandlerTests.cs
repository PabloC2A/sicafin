using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

public sealed class EjecutarInteresMensualHandlerTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    private static IFechaOperativa Fecha(DateOnly hoy)
    {
        var f = Substitute.For<IFechaOperativa>();
        f.Hoy.Returns(hoy);
        return f;
    }

    private static CuentaAhorro LibretaConSaldo()
    {
        var c = CuentaAhorro.Abrir("AHO-01-000041", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        c.Depositar(1000m, c.FechaApertura, "CAJERO1");
        return c;
    }

    [Fact]
    public async Task InteresMensual_SoloConSaldo_YBitacora()
    {
        var hoy = new DateOnly(2026, 2, 1);
        var conSaldo = LibretaConSaldo();
        var vacia = CuentaAhorro.Abrir("AHO-01-000042", Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CuentaAhorro> { conSaldo, vacia });
        var impuestos = Substitute.For<IGrupoImpuestoRepositorio>();
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>()).Returns(1, 2, 3, 4);
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => CuentaContable.Crear((string)call[0]!, "Cuenta", true));
        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(PeriodoContable.Crear(2026, 2));
        var mapeos = Substitute.For<IMapeoContableRepositorio>();
        mapeos.ObtenerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => MapeoContable.Crear(MapeoContable.Global,
                (string)call[0]!, "4.1.01.15.05", "2.1.01.35.05"));
        var cierres = Substitute.For<ICierreContableRepositorio>();
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        var proceso = ProcesoProgramado.Crear("INTERES-AHORRO-MENSUAL", "0 22 30 * *");
        procesos.ObtenerPorNombreAsync("INTERES-AHORRO-MENSUAL", Arg.Any<CancellationToken>())
            .Returns(proceso);
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();

        var handler = new EjecutarInteresMensualHandler(cuentas, impuestos, asientos, plan,
            periodos, mapeos, ContabilidadPruebas.MapeosRol(), cierres, Uow(), Fecha(hoy), procesos, ejecuciones);
        var r = await handler.Handle(new EjecutarInteresMensual(30, "SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(1, r.Valor);
        Assert.True(conSaldo.Saldo > 1000m);
        Assert.Equal(0m, vacia.Saldo);
        await ejecuciones.Received(1).AgregarAsync(Arg.Any<EjecucionProceso>(), Arg.Any<CancellationToken>());
        Assert.NotNull(proceso.UltimaEjecucion);
    }
}
