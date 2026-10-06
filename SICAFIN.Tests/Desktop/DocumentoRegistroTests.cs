using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop;
public sealed class DocumentoRegistroTests
{
    private static SocioRegistroViewModel Crear(IMediator mediator, NavigationStore nav)
    {
        mediator.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        return new(mediator, new SesionActual(), nav) { NumeroDocumento = "1101010104", Nombres = "Juan", Apellidos = "Pérez" };
    }
    [Theory]
    [InlineData("Cedula", "123")]
    [InlineData("RUC", "123")]
    [InlineData("Pasaporte", "ABC")]
    public async Task FormatoInvalido_NoConsultaNiAvanza(string tipo, string numero)
    {
        var med = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = Crear(med, nav);
        vm.TipoDocumento = tipo; vm.NumeroDocumento = numero;
        Assert.False(vm.ValidadorPaso(0)); Assert.False(await vm.VerificarDocumentoAsync());
        await med.DidNotReceive().Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Duplicado_BloqueaPasoYRegistro()
    {
        var med = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = Crear(med, nav);
        med.Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>()).Returns(Resultado<bool>.Exitoso(false));
        Assert.False(await vm.ValidadorPasoAsync(0)); Assert.True(vm.HasErrors); Assert.False(vm.RegistrarCommand.CanExecute(null));
    }
    [Fact]
    public async Task FalloConsulta_PermiteReintentarSinDarDisponible()
    {
        var med = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = Crear(med, nav);
        med.Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>()).Returns(Resultado<bool>.Fallido(DomainError.Invalid("Prueba")), Resultado<bool>.Exitoso(true));
        Assert.False(await vm.VerificarDocumentoAsync()); Assert.Contains("reintentar", vm.EstadoDocumento);
        Assert.True(await vm.VerificarDocumentoAsync()); Assert.Equal("Documento disponible.", vm.EstadoDocumento);
    }
    [Fact]
    public async Task CambiarDocumentoDuranteConsulta_DescartaResultadoAnterior()
    {
        var med = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = Crear(med, nav);
        var pendiente = new TaskCompletionSource<Resultado<bool>>();
        med.Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var consulta = vm.VerificarDocumentoAsync(); Assert.True(vm.VerificandoDocumento);
        vm.NumeroDocumento = "1701234567"; pendiente.SetResult(Resultado<bool>.Exitoso(true));
        Assert.False(await consulta); Assert.Empty(vm.EstadoDocumento); Assert.False(vm.VerificandoDocumento);
    }
    [Fact]
    public async Task VerificacionVigente_SeReutilizaYSeInvalidaAlCambiarTipo()
    {
        var med = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = Crear(med, nav);
        med.Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>()).Returns(Resultado<bool>.Exitoso(true));
        Assert.True(await vm.VerificarDocumentoAsync()); Assert.True(await vm.VerificarDocumentoAsync());
        await med.Received(1).Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>());
        vm.TipoDocumento = "Pasaporte"; vm.NumeroDocumento = "AB123456";
        Assert.False(vm.DocumentoNumerico); Assert.True(await vm.VerificarDocumentoAsync());
        await med.Received(2).Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task SalirYReactivar_DescartaConsultaDeVidaAnterior()
    {
        var med = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = Crear(med, nav);
        var pendiente = new TaskCompletionSource<Resultado<bool>>();
        med.Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var consulta = vm.VerificarDocumentoAsync(); vm.Desactivar(); vm.Activar(); pendiente.SetResult(Resultado<bool>.Exitoso(true));
        Assert.False(await consulta); Assert.NotEqual("Documento disponible.", vm.EstadoDocumento);
    }
}
