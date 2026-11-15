using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ResumenesCalidadFase3Tests
{
    [Fact]
    public async Task ConsultaTardia_NoPublicaDatosTrasReiniciarLaMismaSesion()
    {
        var mediator = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<ResumenAnualDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore();
        var sesion = ContabilidadFase8Datos.Sesion();
        var vm = new ResumenesAnualesViewModel(mediator, sesion, nav, FechaFija.Defecto);
        sesion.Iniciar(sesion.Sesion! with { });
        pendiente.SetResult(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso(
            [new(Guid.NewGuid(), 2026, "1.1.01", "01", "USD", 25m, 0m, 25m)]));
        await vm.CargaActual;
        Assert.False(vm.MostrarResultados);
        Assert.True(vm.Paginador.Vacio);
        Assert.Null(vm.ErrorConsulta);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task GuardadoTardio_NoLimpiaFormularioNiNotificaEnOtraVidaOSesion(bool cambiarSesion, bool fallo)
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso([]));
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Any<RegistrarResumenAnual>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore();
        var sesion = ContabilidadFase8Datos.Sesion();
        var vm = new ResumenesAnualesViewModel(mediator, sesion, nav, FechaFija.Defecto);
        await vm.CargaActual;
        vm.NuevoRegistroCommand.Execute(null);
        vm.CuentaRegistro = "1.1.01.05.01"; vm.OficinaRegistro = "01"; vm.DebeRegistro = 25m;
        var guardar = vm.GuardarRegistroCommand.ExecuteAsync(null);
        if (cambiarSesion) sesion.Iniciar(sesion.Sesion! with { });
        else { vm.Desactivar(); vm.Activar(); }
        pendiente.SetResult(fallo ? Resultado<Guid>.Fallido(DomainError.BusinessRule("Rechazo anterior")) : Resultado<Guid>.Exitoso(Guid.NewGuid()));
        await guardar;

        Assert.True(vm.MostrarRegistro);
        Assert.Equal("1.1.01.05.01", vm.CuentaRegistro);
        Assert.Null(vm.ErrorRegistro);
        Assert.False(nav.HayNotificacionAbierta);
        await mediator.Received(1).Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GuardadoConfirmado_ConRecargaFallida_NoReenviaElRegistro()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromResult(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso([])),
            Task.FromResult(Resultado<IReadOnlyList<ResumenAnualDto>>.Fallido(DomainError.BusinessRule("Lectura no disponible"))));
        mediator.Send(Arg.Any<RegistrarResumenAnual>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var nav = new NavigationStore();
        var vm = new ResumenesAnualesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto);
        await vm.CargaActual;
        vm.NuevoRegistroCommand.Execute(null);
        vm.CuentaRegistro = "1.1.01.05.01"; vm.OficinaRegistro = "01";
        await vm.GuardarRegistroCommand.ExecuteAsync(null);
        Assert.False(vm.MostrarRegistro);
        Assert.Null(vm.ErrorRegistro);
        Assert.Equal("Lectura no disponible", vm.ErrorConsulta);
        await vm.GuardarRegistroCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Any<RegistrarResumenAnual>(), Arg.Any<CancellationToken>());
    }
}
