using MediatR;
using NSubstitute;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class BusquedaGlobalViewModelTests
{
    [Fact]
    public void Resultados_SeparanSociosDePantallasYNotificanCambios()
    {
        using var store = new NavigationStore();
        var vm = new BusquedaGlobalViewModel(Substitute.For<IMediator>(), store);
        var notificado = false;
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.GruposResultados)) notificado = true; };
        vm.Resultados.Add(new ResultadoBusqueda("Pantalla", "Lista de socios", "Consulta", MaterialIconKind.AccountOutline, "Socios", null));
        vm.Resultados.Add(new ResultadoBusqueda("Socio", "Socio ficticio", "CLI-01", MaterialIconKind.AccountOutline, "FichaSocio", Guid.NewGuid()));
        Assert.Equal(2, vm.GruposResultados.Count());
        Assert.Equal("Socios encontrados", vm.GruposResultados.Last().Nombre);
        Assert.True(notificado);
        vm.Resultados.Clear();
        Assert.Empty(vm.GruposResultados);
    }

    [Fact]
    public void Inicio_MuestraAccesosRapidosSinConsultarSocios()
    {
        using var store = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        var vm = new BusquedaGlobalViewModel(mediador, store);
        Assert.True(vm.MostrarAyudaBusqueda);
        Assert.Equal(4, vm.AccesosRapidos.Count);
        Assert.Empty(mediador.ReceivedCalls());
    }
    [Fact]
    public async Task RespuestaAntigua_NoRestauraResultadosDeUnaBusquedaBorrada()
    {
        using var store = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        var respuesta = new TaskCompletionSource<SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Clientes.Dtos.ListaPaginada<SICAFIN.Application.Clientes.Dtos.ClienteDto>>>();
        mediador.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarClientes>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        var vm = new BusquedaGlobalViewModel(mediador, store) { Busqueda = "socios" };
        var anterior = vm.BuscarCommand.ExecuteAsync("socios");
        vm.Busqueda = "";
        respuesta.SetResult(SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Clientes.Dtos.ListaPaginada<SICAFIN.Application.Clientes.Dtos.ClienteDto>>.Exitoso(new([], 0, 1, 8, 0)));
        await anterior;
        Assert.Empty(vm.Resultados);
        Assert.False(vm.HayErrorBusqueda);
        vm.Desactivar();
    }

    [Fact]
    public async Task FalloConsultaSocios_MantieneAccesosAPantallas()
    {
        using var store = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Clientes.Dtos.ListaPaginada<SICAFIN.Application.Clientes.Dtos.ClienteDto>>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        var vm = new BusquedaGlobalViewModel(mediador, store);
        await vm.BuscarCommand.ExecuteAsync("socios");
        Assert.True(vm.HayErrorBusqueda);
        Assert.Contains(vm.Resultados, r => r.RouteKey == "Socios");
    }

    [Fact]
    public async Task SesionSinPermiso_NoSugiereRutasNiConsultaSocios()
    {
        using var store = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        var vm = new BusquedaGlobalViewModel(mediador, store, new SICAFIN.Desktop.Services.SesionActual());
        Assert.Empty(vm.AccesosRapidos);
        await vm.BuscarCommand.ExecuteAsync("socios");
        Assert.Empty(vm.Resultados);
        Assert.Empty(mediador.ReceivedCalls());
    }

    [Theory]
    [InlineData("credito", "SolicitudCredito")]
    [InlineData("prestamo", "SolicitudCredito")]
    [InlineData("deposito", "DepositoAhorro")]
    [InlineData("arqueo", "ArqueoCaja")]
    [InlineData("cliente", "Socios")]
    public async Task BuscarPantalla_AceptaTextoSinTildesYSinonimos(string texto, string rutaEsperada)
    {
        using var store = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Clientes.Dtos.ListaPaginada<SICAFIN.Application.Clientes.Dtos.ClienteDto>>.Exitoso(new([], 0, 1, 8, 0)));
        var vm = new BusquedaGlobalViewModel(mediador, store);

        await vm.BuscarCommand.ExecuteAsync(texto);

        Assert.Contains(vm.Resultados, resultado => resultado.RouteKey == rutaEsperada);
        vm.Desactivar();
    }
}
