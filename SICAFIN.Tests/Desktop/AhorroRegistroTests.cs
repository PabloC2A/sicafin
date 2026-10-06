using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop;
public sealed class AhorroRegistroTests
{
    [Fact]
    public async Task ConsultaFallidaSePuedeReintentarSinCrearCuenta()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        mediator.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        var producto = new ProductoAhorroDto(Guid.NewGuid(), "Ahorro", null, "Vista", 1, 20, null, true);
        mediator.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Fallido(DomainError.Invalid("Prueba")), Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([producto]));
        var vm = new SocioRegistroViewModel(mediator, new SesionActual(), nav);
        vm.PrepararCuentaAhorro = true;
        await vm.CargaActual;
        Assert.NotNull(vm.ErrorProductosAhorro);
        Assert.False(vm.CargandoProductosAhorro);
        await vm.ReintentarProductosAhorroCommand.ExecuteAsync(null);
        Assert.Null(vm.ErrorProductosAhorro);
        Assert.Single(vm.ProductosAhorro);
        await mediator.DidNotReceive().Send(Arg.Any<SICAFIN.Application.Ahorros.Comandos.AbrirCuentaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PreparacionSeparaUsuariosYSociosYSeRetiraAlCompletar()
    {
        using var nav = new NavigationStore();
        var socio = Guid.NewGuid(); var producto = Guid.NewGuid();
        nav.PrepararAhorroRegistro("uno", socio, producto);
        Assert.Equal(producto, nav.ObtenerAhorroRegistro("uno", socio));
        Assert.Null(nav.ObtenerAhorroRegistro("dos", socio));
        Assert.Null(nav.ObtenerAhorroRegistro("uno", Guid.NewGuid()));
        nav.CompletarAhorroRegistro("uno", socio);
        Assert.Null(nav.ObtenerAhorroRegistro("uno", socio));
    }

    [Fact]
    public async Task OpcionEsVoluntariaYExigeProductoActivoCuandoSeMarca()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        mediator.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        var activo = new ProductoAhorroDto(Guid.NewGuid(), "Ahorro", null, "Vista", 1, 20, null, true);
        mediator.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([activo, activo with { Id = Guid.NewGuid(), Activo = false }, activo with { Id = Guid.NewGuid(), Tipo = "PlazoFijo" }]));
        var vm = new SocioRegistroViewModel(mediator, new SesionActual(), nav) { SucursalId = Guid.NewGuid() };
        Assert.True(vm.ValidadorPaso(1));
        await mediator.DidNotReceive().Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>());
        vm.PrepararCuentaAhorro = true;
        await vm.CargaActual;
        Assert.Single(vm.ProductosAhorro);
        Assert.False(vm.ValidadorPaso(1));
        vm.ProductoAhorro = activo;
        Assert.True(vm.ValidadorPaso(1));
        vm.ProductoAhorro = activo with { Activo = false };
        Assert.False(vm.ValidadorPaso(1));
        vm.PrepararCuentaAhorro = false;
        Assert.True(vm.ValidadorPaso(1));
    }
}
