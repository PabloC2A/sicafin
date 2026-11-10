using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

public sealed class HabilitarProductoCreditoHandlerTests
{
    private static ProductoCredito Producto() => ProductoCredito.Crear("Microcrédito", 18m, 100m, 5000m, 24);

    private static (HabilitarProductoCreditoHandler Handler, IUnitOfWork Uow) Armar(
        ProductoCredito producto, params RolContableCredito[] roles)
    {
        var productos = Substitute.For<IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var mapeos = Substitute.For<IMapeoRolCreditoRepositorio>();
        mapeos.ListarPorProductoAsync(producto.Id, Arg.Any<CancellationToken>())
            .Returns(roles.Select(r => MapeoRolCredito.Crear(producto.Id, r, "1.1.01.05.05")).ToList());
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return (new HabilitarProductoCreditoHandler(productos, mapeos, uow), uow);
    }

    [Fact]
    public async Task ConTodosLosRoles_HabilitaYGuarda()
    {
        var producto = Producto();
        var (handler, uow) = Armar(producto, [.. RolContableCreditoExtensiones.Requeridos]);

        var r = await handler.Handle(new HabilitarProductoCredito(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(producto.Activo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinRoles_RechazaListandoLosQueFaltan_SinHabilitarNiGuardar()
    {
        var producto = Producto();
        var (handler, uow) = Armar(producto, RolContableCredito.CarteraDeCreditos);

        var r = await handler.Handle(new HabilitarProductoCredito(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        var mensaje = r.Errores[0].Mensaje;
        Assert.Contains("fondos de crédito", mensaje);
        Assert.Contains("intereses sobre créditos", mensaje);
        Assert.Contains("gasto por provisión de cartera", mensaje);
        Assert.Contains("provisión acumulada de cartera", mensaje);
        Assert.DoesNotContain("cartera de créditos,", mensaje);
        Assert.False(producto.Activo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnRolSoloPorCanalDePago_NoCuentaComoRolConfigurado()
    {
        // La cuenta de fondos de un canal no reemplaza la cuenta por defecto del producto.
        var producto = Producto();
        var productos = Substitute.For<IProductoCreditoRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var mapeos = Substitute.For<IMapeoRolCreditoRepositorio>();
        var roles = RolContableCreditoExtensiones.Requeridos
            .Select(r => r == RolContableCredito.ReferenciaFondos
                ? MapeoRolCredito.Crear(producto.Id, r, "1.1.01.05.05", Guid.CreateVersion7())
                : MapeoRolCredito.Crear(producto.Id, r, "1.1.01.05.05"))
            .ToList();
        mapeos.ListarPorProductoAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(roles);
        var handler = new HabilitarProductoCreditoHandler(productos, mapeos, Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(new HabilitarProductoCredito(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("fondos de crédito", r.Errores[0].Mensaje);
        Assert.False(producto.Activo);
    }

    [Fact]
    public async Task ProductoInexistente_NoEncontrado()
    {
        var handler = new HabilitarProductoCreditoHandler(
            Substitute.For<IProductoCreditoRepositorio>(),
            Substitute.For<IMapeoRolCreditoRepositorio>(), Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(new HabilitarProductoCredito(Guid.NewGuid(), "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }
}
