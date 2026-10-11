using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Desactivar, reactivar y actualizar una cuenta contable con las reglas de Fineract: lo único que impide desactivar es
/// que esté asignada a un mapeo; tener movimientos no lo impide.
/// </summary>
public sealed class DesactivarCuentaContableHandlerTests
{
    private static ICuentaContableRepositorio CuentasCon(CuentaContable cuenta, bool asignadaAMapeo = false)
    {
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ObtenerPorCodigoAsync(cuenta.Codigo, Arg.Any<CancellationToken>()).Returns(cuenta);
        cuentas.EstaAsignadaAMapeoAsync(cuenta.Codigo, Arg.Any<CancellationToken>()).Returns(asignadaAMapeo);
        return cuentas;
    }

    [Fact]
    public async Task DesactivarCuenta_AsignadaAUnMapeo_RechazaYNoGuarda()
    {
        // Fineract no permite deshabilitar una cuenta asignada a un producto (PRODUCT_MAPPING).
        var cuenta = CuentaContable.Crear("2.1.01.35.05", "Ahorros", posteable: true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarCuentaContableHandler(CuentasCon(cuenta, asignadaAMapeo: true), uow);

        var r = await handler.Handle(new DesactivarCuentaContable("2.1.01.35.05", "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Contains("mapeo", r.Errores[0].Mensaje);
        Assert.True(cuenta.Activa);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DesactivarCuenta_SinMapeo_SeDesactivaAunqueTengaMovimientos()
    {
        // El handler ya no consulta movimientos: una cuenta con historia se desactiva y la historia queda.
        var cuenta = CuentaContable.Crear("1.1.01.05.05", "Efectivo", posteable: true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new DesactivarCuentaContableHandler(CuentasCon(cuenta), uow);

        var r = await handler.Handle(new DesactivarCuentaContable("1.1.01.05.05", "ADMIN"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        Assert.False(cuenta.Activa);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DesactivarCuenta_Inexistente_NoEncontrada()
    {
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        var handler = new DesactivarCuentaContableHandler(cuentas, Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(new DesactivarCuentaContable("9.9.9", "ADMIN"), CancellationToken.None);

        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task ReactivarCuenta_DejaLaCuentaActivaDeNuevo()
    {
        var cuenta = CuentaContable.Crear("1.1.01.05.05", "Efectivo", posteable: true);
        cuenta.Desactivar();
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new ReactivarCuentaContableHandler(CuentasCon(cuenta), uow);

        var r = await handler.Handle(new ReactivarCuentaContable("1.1.01.05.05", "ADMIN"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(cuenta.Activa);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarCuenta_ApagaYEnciendeElAsientoManual()
    {
        var cuenta = CuentaContable.Crear("2.1.01.35.05", "Ahorros", posteable: true);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new ActualizarCuentaContableHandler(CuentasCon(cuenta), uow);

        var apaga = await handler.Handle(
            new ActualizarCuentaContable("2.1.01.35.05", "ADMIN", PermiteAsientoManual: false), CancellationToken.None);
        Assert.True(apaga.EsExitoso);
        Assert.False(cuenta.PermiteAsientoManual);
        Assert.Equal("Ahorros", cuenta.Nombre);

        var enciende = await handler.Handle(
            new ActualizarCuentaContable("2.1.01.35.05", "ADMIN", PermiteAsientoManual: true), CancellationToken.None);
        Assert.True(enciende.EsExitoso);
        Assert.True(cuenta.PermiteAsientoManual);
    }

    [Fact]
    public async Task ActualizarCuenta_CambiaNombreYDescripcionSinTocarLaBandera()
    {
        var cuenta = CuentaContable.Crear("2.1.01.35.05", "Ahorros", posteable: true, permiteAsientoManual: false);
        var handler = new ActualizarCuentaContableHandler(CuentasCon(cuenta), Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(
            new ActualizarCuentaContable("2.1.01.35.05", "ADMIN", Nombre: "Ahorros a la vista", Descripcion: "Socios"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal("Ahorros a la vista", cuenta.Nombre);
        Assert.Equal("Socios", cuenta.Descripcion);
        Assert.False(cuenta.PermiteAsientoManual);
    }

    [Fact]
    public async Task ActualizarCuenta_Inexistente_NoEncontrada()
    {
        var handler = new ActualizarCuentaContableHandler(
            Substitute.For<ICuentaContableRepositorio>(), Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(
            new ActualizarCuentaContable("9.9.9", "ADMIN", PermiteAsientoManual: false), CancellationToken.None);

        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }
}
