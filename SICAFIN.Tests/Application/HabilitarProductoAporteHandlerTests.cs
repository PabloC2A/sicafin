using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

public sealed class HabilitarProductoAporteHandlerTests
{
    private static (HabilitarProductoAporteHandler Handler, ProductoAporte Producto, IUnitOfWork Uow) Armar(
        params MapeoRolAporte[] mapeos)
    {
        var producto = ProductoAporte.Crear("Certificados", 10m);
        var productos = Substitute.For<IProductoAporteRepositorio>();
        productos.ObtenerPorIdAsync(producto.Id, Arg.Any<CancellationToken>()).Returns(producto);
        var repo = Substitute.For<IMapeoRolAporteRepositorio>();
        repo.ListarPorProductoAsync(producto.Id, Arg.Any<CancellationToken>())
            .Returns(mapeos.Select(m => MapeoRolAporte.Crear(producto.Id, m.Rol, m.CuentaCodigo, m.MedioPagoId)).ToList());
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return (new HabilitarProductoAporteHandler(productos, repo, uow), producto, uow);
    }

    private static MapeoRolAporte Rol(RolContableAporte rol, Guid? canal = null) =>
        MapeoRolAporte.Crear(Guid.CreateVersion7(), rol, "1.1.01.05.05", canal);

    [Fact]
    public async Task ConTodosLosRoles_HabilitaYGuarda()
    {
        var (handler, producto, uow) = Armar(
            Rol(RolContableAporte.ReferenciaFondos), Rol(RolContableAporte.CapitalSocial));

        var r = await handler.Handle(new HabilitarProductoAporte(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.True(producto.Activo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinRoles_RechazaListandoLosQueFaltan_SinHabilitar()
    {
        var (handler, producto, uow) = Armar(Rol(RolContableAporte.ReferenciaFondos));

        var r = await handler.Handle(new HabilitarProductoAporte(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("capital social", r.Errores[0].Mensaje);
        Assert.DoesNotContain("fondos de aportes", r.Errores[0].Mensaje);
        Assert.False(producto.Activo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FondosSoloPorCanal_NoReemplazanLaCuentaPorDefecto()
    {
        var (handler, producto, _) = Armar(
            Rol(RolContableAporte.ReferenciaFondos, Guid.CreateVersion7()), Rol(RolContableAporte.CapitalSocial));

        var r = await handler.Handle(new HabilitarProductoAporte(producto.Id, "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Contains("fondos de aportes", r.Errores[0].Mensaje);
        Assert.False(producto.Activo);
    }

    [Fact]
    public async Task ProductoInexistente_NoEncontrado()
    {
        var handler = new HabilitarProductoAporteHandler(
            Substitute.For<IProductoAporteRepositorio>(),
            Substitute.For<IMapeoRolAporteRepositorio>(), Substitute.For<IUnitOfWork>());

        var r = await handler.Handle(new HabilitarProductoAporte(Guid.NewGuid(), "CONTADOR"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public void RolesDeAporte_ClaseDeCuentaYCanal()
    {
        Assert.Equal(TipoCuenta.Activo, Assert.Single(RolContableAporte.ReferenciaFondos.TiposPermitidos()));
        Assert.Equal(TipoCuenta.Patrimonio, Assert.Single(RolContableAporte.CapitalSocial.TiposPermitidos()));
        Assert.Contains("canal", Assert.Throws<DomainException>(() =>
            MapeoRolAporte.Crear(Guid.CreateVersion7(), RolContableAporte.CapitalSocial, "3.1.03.05.05", Guid.CreateVersion7()))
            .Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TipoCuenta.Patrimonio,
            Assert.Single(ActividadFinanciera.ExcedentesPorDistribuir.TiposPermitidos()));
    }
}
