using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

public sealed class HabilitarProductoAhorroHandlerTests
{
    private static ProductoAhorro Producto(bool sobregiro = false) =>
        ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            terminos: sobregiro ? TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m) : null);

    private static (HabilitarProductoAhorroHandler Handler, IUnitOfWork Uow) Armar(
        ProductoAhorro producto, params RolContableAhorro[] roles)
    {
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var mapeos = Substitute.For<IMapeoRolProductoRepositorio>();
        mapeos.ListarPorProductoAsync(producto.Id, Arg.Any<CancellationToken>())
            .Returns(roles.Select(r => MapeoRolProducto.Crear(producto.Id, r, "1.1.01.05.05")).ToList());
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return (new HabilitarProductoAhorroHandler(productos, mapeos, uow), uow);
    }

    [Fact]
    public async Task ConTodosLosRoles_HabilitaYGuarda()
    {
        var producto = Producto();
        var (handler, uow) = Armar(producto, [.. RolContableAhorroExtensiones.Requeridos(false)]);

        var r = await handler.Handle(new HabilitarProductoAhorro(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(producto.Activo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    private static ProductoAhorro ProductoConSeguimiento() =>
        ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m,
            inactividad: InactividadAhorro.Crear(true, 30, 60, 90));

    [Fact]
    public async Task ConSeguimientoDeInactividad_ExigeElPasivoPorCuentasInactivas()
    {
        var producto = ProductoConSeguimiento();
        var (handler, uow) = Armar(producto, [.. RolContableAhorroExtensiones.Requeridos(false)]);

        var r = await handler.Handle(new HabilitarProductoAhorro(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("pasivo por cuentas inactivas", r.Errores[0].Mensaje);
        Assert.False(producto.Activo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConSeguimientoDeInactividad_YSuPasivo_Habilita()
    {
        var producto = ProductoConSeguimiento();
        var (handler, _) = Armar(producto,
            [.. RolContableAhorroExtensiones.Requeridos(false, seguimientoDeInactividad: true)]);

        var r = await handler.Handle(new HabilitarProductoAhorro(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(producto.Activo);
    }

    [Fact]
    public void SinSeguimiento_ElPasivoPorCuentasInactivasNoSeExige()
    {
        Assert.DoesNotContain(RolContableAhorro.PasivoPorEscheat, RolContableAhorroExtensiones.Requeridos(false));
        Assert.Contains(RolContableAhorro.PasivoPorEscheat,
            RolContableAhorroExtensiones.Requeridos(false, seguimientoDeInactividad: true));
    }

    [Fact]
    public async Task SinRoles_RechazaListandoLosQueFaltan_SinHabilitarNiGuardar()
    {
        var producto = Producto();
        var (handler, uow) = Armar(producto, RolContableAhorro.Control);

        var r = await handler.Handle(new HabilitarProductoAhorro(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        var mensaje = r.Errores[0].Mensaje;
        Assert.Contains("fondos de ahorro", mensaje);
        Assert.Contains("intereses sobre ahorros", mensaje);
        Assert.Contains("intereses causados por pagar", mensaje);
        Assert.Contains("ingresos por cargos", mensaje);
        Assert.DoesNotContain("depósitos de socios", mensaje);
        Assert.False(producto.Activo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConSobregiro_ExigeElControlDeSobregiro()
    {
        var producto = Producto(sobregiro: true);
        var (handler, _) = Armar(producto, [.. RolContableAhorroExtensiones.Requeridos(false)]);

        var r = await handler.Handle(new HabilitarProductoAhorro(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("sobregiros concedidos", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task ProductoInexistente_NoEncontrado()
    {
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        var handler = new HabilitarProductoAhorroHandler(productos,
            Substitute.For<IMapeoRolProductoRepositorio>(), Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(new HabilitarProductoAhorro(Guid.NewGuid(), "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
    }
}
