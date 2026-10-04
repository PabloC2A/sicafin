using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class LoginViewModelTests
{
    [Fact]
    public async Task Entrar_SinDatos_NoConsultaYExplicaLoNecesario()
    {
        var mediador = Substitute.For<IMediator>();
        var vm = new LoginViewModel(mediador, new SesionActual());
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.ErrorMessage);
        Assert.Empty(mediador.ReceivedCalls());
    }

    [Fact]
    public async Task Entrar_Fallo_ConservaUsuarioYLimpiaYOcultaLaClave()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AutenticarUsuario>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<SesionDto>.Fallido(new DomainError("prueba", "Credenciales no válidas.")));
        var vm = new LoginViewModel(mediador, new SesionActual()) { CodigoCajero = "operador-prueba", Password = "ClaveFicticia1!", IsPasswordVisible = true };
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.Equal("operador-prueba", vm.CodigoCajero);
        Assert.Empty(vm.Password);
        Assert.False(vm.IsPasswordVisible);
        Assert.Equal("Credenciales no válidas.", vm.ErrorMessage);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Entrar_Exito_IniciaSesionYLimpiaLaClaveAntesDeNavegar()
    {
        var mediador = Substitute.For<IMediator>();
        var sesion = new SesionActual();
        var datos = new SesionDto(Guid.NewGuid(), "operador-prueba", "Usuario ficticio", Guid.NewGuid(), "Cajero", [], DateTime.UtcNow);
        mediador.Send(Arg.Any<AutenticarUsuario>(), Arg.Any<CancellationToken>()).Returns(Resultado<SesionDto>.Exitoso(datos));
        var vm = new LoginViewModel(mediador, sesion) { CodigoCajero = " operador-prueba ", Password = "ClaveFicticia1!", IsPasswordVisible = true };
        var navegacion = false;
        vm.LoginSucceeded += _ => { navegacion = true; Assert.Empty(vm.Password); Assert.False(vm.IsPasswordVisible); };
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.True(navegacion);
        Assert.Equal(datos, sesion.Sesion);
        await mediador.Received(1).Send(Arg.Is<AutenticarUsuario>(c => c.Codigo == "operador-prueba" && c.ClavePlana == "ClaveFicticia1!"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Entrar_EnCurso_NoDuplicaConsultaNiRevelaClave()
    {
        var mediador = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<SesionDto>>();
        mediador.Send(Arg.Any<AutenticarUsuario>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new LoginViewModel(mediador, new SesionActual()) { CodigoCajero = "operador-prueba", Password = "ClaveFicticia1!" };
        var envio = vm.LoginCommand.ExecuteAsync(null);
        Assert.True(vm.IsBusy);
        vm.TogglePasswordVisibilityCommand.Execute(null);
        Assert.False(vm.IsPasswordVisible);
        Assert.False(vm.LoginCommand.CanExecute(null));
        pendiente.SetResult(Resultado<SesionDto>.Fallido(new DomainError("prueba", "Credenciales no válidas.")));
        await envio;
        await mediador.Received(1).Send(Arg.Any<AutenticarUsuario>(), Arg.Any<CancellationToken>());
    }
}
