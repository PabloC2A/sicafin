using NSubstitute;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Application;

public sealed class SubordinarSucursalHandlerTests
{
    [Fact]
    public async Task Subordinar_CicloAB_Rechaza()
    {
        var matriz = Sucursal.Crear("Matriz", "01");
        var agencia = Sucursal.Crear("Agencia", "02");
        agencia.SubordinarA(matriz.Id);
        matriz.SubordinarA(agencia.Id);

        var repos = Substitute.For<ISucursalRepositorio>();
        repos.ObtenerPorIdAsync(matriz.Id, Arg.Any<CancellationToken>()).Returns(matriz);
        repos.ObtenerPorIdAsync(agencia.Id, Arg.Any<CancellationToken>()).Returns(agencia);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new SubordinarSucursalHandler(repos, uow);

        var r = await handler.Handle(new SubordinarSucursal(matriz.Id, agencia.Id, "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Subordinar_MadreInactiva_ReglaNegocio()
    {
        var madre = Sucursal.Crear("Matriz", "01");
        madre.Desactivar();
        var hija = Sucursal.Crear("Guamaní", "02");
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(hija.Id, Arg.Any<CancellationToken>()).Returns(hija);
        sucursales.ObtenerPorIdAsync(madre.Id, Arg.Any<CancellationToken>()).Returns(madre);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new SubordinarSucursalHandler(sucursales, uow);

        var r = await handler.Handle(
            new SubordinarSucursal(hija.Id, madre.Id, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Subordinar_Ok()
    {
        var madre = Sucursal.Crear("Matriz", "01");
        var hija = Sucursal.Crear("Guamaní", "02");
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(hija.Id, Arg.Any<CancellationToken>()).Returns(hija);
        sucursales.ObtenerPorIdAsync(madre.Id, Arg.Any<CancellationToken>()).Returns(madre);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new SubordinarSucursalHandler(sucursales, uow);

        var r = await handler.Handle(
            new SubordinarSucursal(hija.Id, madre.Id, "admin"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(madre.Id, hija.PadreId);
    }
}
