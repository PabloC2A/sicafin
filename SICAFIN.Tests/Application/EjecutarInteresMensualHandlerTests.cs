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
        var cierres = Substitute.For<ICierreContableRepositorio>();
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        var proceso = ProcesoProgramado.Crear("INTERES-AHORRO-MENSUAL", "0 22 30 * *");
        procesos.ObtenerPorNombreAsync("INTERES-AHORRO-MENSUAL", Arg.Any<CancellationToken>())
            .Returns(proceso);
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();

        var handler = new EjecutarInteresMensualHandler(cuentas, impuestos, asientos, plan,
            periodos, ContabilidadPruebas.RolesDeAhorroCompletos(), cierres, Uow(), Fecha(hoy), procesos, ejecuciones);
        var r = await handler.Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(1, r.Valor);
        Assert.True(conSaldo.Saldo > 1000m);
        Assert.Equal(0m, vacia.Saldo);
        await ejecuciones.Received(1).AgregarAsync(Arg.Any<EjecucionProceso>(), Arg.Any<CancellationToken>());
        Assert.NotNull(proceso.UltimaEjecucion);
    }

    [Fact]
    public async Task InteresMensual_FalloContableEnSegundaCuenta_DescartaCambiosYRegistraFalloEnBitacora()
    {
        var hoy = new DateOnly(2026, 2, 1);
        var okProd = Guid.CreateVersion7();
        var badProd = Guid.CreateVersion7();
        var c1 = CuentaAhorro.Abrir("AHO-01-000043", Guid.CreateVersion7(), okProd, Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        c1.Depositar(1000m, c1.FechaApertura, "CAJERO1");
        var c2 = CuentaAhorro.Abrir("AHO-01-000044", Guid.CreateVersion7(), badProd, Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        c2.Depositar(1000m, c2.FechaApertura, "CAJERO1");

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro> { c1, c2 });
        var roles = Substitute.For<IMapeoRolProductoRepositorio>();
        roles.ObtenerAsync(okProd, Arg.Any<RolContableAhorro>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => MapeoRolProducto.Crear(okProd, (RolContableAhorro)call[1]!, "2.1.01.35.05"));
        roles.ObtenerAsync(badProd, Arg.Any<RolContableAhorro>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((MapeoRolProducto?)null);

        var proceso = ProcesoProgramado.Crear("INTERES-AHORRO-MENSUAL", "0 22 30 * *");
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        procesos.ObtenerPorNombreAsync("INTERES-AHORRO-MENSUAL", Arg.Any<CancellationToken>()).Returns(proceso);
        EjecucionProceso? ejRegistrada = null;
        var ejecuciones = Substitute.For<IEjecucionProcesoRepositorio>();
        ejecuciones.AgregarAsync(Arg.Do<EjecucionProceso>(e => ejRegistrada = e), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var uow = Uow();

        var handler = new EjecutarInteresMensualHandler(cuentas, Substitute.For<IGrupoImpuestoRepositorio>(),
            ContabilidadPruebas.Asientos(), ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(),
            roles, Substitute.For<ICierreContableRepositorio>(), uow, Fecha(hoy), procesos, ejecuciones);

        var r = await handler.Handle(new EjecutarInteresMensual("SISTEMA"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        uow.Received(1).DescartarCambios();
        Assert.NotNull(ejRegistrada);
        Assert.Equal(EstadoEjecucion.Fallo, ejRegistrada.Estado);
    }
}
