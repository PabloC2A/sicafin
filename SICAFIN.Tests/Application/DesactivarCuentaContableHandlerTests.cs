using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

public sealed class DesactivarCuentaContableHandlerTests
{
    [Fact]
    public async Task DesactivarCuenta_ConMovimientos_Rechaza()
    {
        var cuenta = CuentaContable.Crear("1.1.01.05.05", "Efectivo", posteable: true);
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.TieneMovimientosAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarCuentaContableHandler(cuentas, asientos, uow);

        var r = await handler.Handle(new DesactivarCuentaContable("1.1.01.05.05", "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.True(cuenta.Activa);
    }

    [Fact]
    public async Task DesactivarCuenta_AsignadaAUnMapeo_RechazaYNoGuarda()
    {
        // Fineract no permite borrar una cuenta asignada a un producto (PRODUCT_MAPPING).
        var cuenta = CuentaContable.Crear("2.1.01.35.05", "Ahorros", posteable: true);
        var uow = Substitute.For<IUnitOfWork>();
        var cuentas = CuentasConMapeo(cuenta, asignada: true);
        var handler = new DesactivarCuentaContableHandler(cuentas, SinMovimientos(), uow);

        var r = await handler.Handle(new DesactivarCuentaContable("2.1.01.35.05", "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("mapeo", r.Errores[0].Mensaje);
        Assert.True(cuenta.Activa);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DesactivarCuenta_SinMovimientosNiMapeo_SeDesactiva()
    {
        var cuenta = CuentaContable.Crear("2.1.01.35.05", "Ahorros", posteable: true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarCuentaContableHandler(CuentasConMapeo(cuenta, asignada: false), SinMovimientos(), uow);

        var r = await handler.Handle(new DesactivarCuentaContable("2.1.01.35.05", "ADMIN"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        Assert.False(cuenta.Activa);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    private static ICuentaContableRepositorio CuentasConMapeo(CuentaContable cuenta, bool asignada)
    {
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        cuentas.EstaAsignadaAMapeoAsync(cuenta.Codigo, Arg.Any<CancellationToken>()).Returns(asignada);
        return cuentas;
    }

    private static IAsientoRepositorio SinMovimientos()
    {
        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.TieneMovimientosAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        return asientos;
    }
}
