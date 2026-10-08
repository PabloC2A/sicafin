using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Personal;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class PersonalCancelacionTests
{
    [Fact]
    public async Task RecargaManual_AlSalirCancelaTokenYDescartaRespuestaTardia()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        using var navegacion = new NavigationStore();
        var pantalla = new PersonalViewModel(mediador, new SesionActual(), navegacion, Substitute.For<IDialogService>());
        await pantalla.CargaActual;
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<SucursalDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokenConsulta = CancellationToken.None;
        mediador.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(info =>
        {
            tokenConsulta = info.Arg<CancellationToken>();
            return pendiente.Task;
        });
        var recarga = pantalla.CargarCommand.ExecuteAsync(null);
        pantalla.Desactivar();
        Assert.True(tokenConsulta.IsCancellationRequested);
        pendiente.SetResult(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        await recarga;
        Assert.False(pantalla.IsBusy);
        Assert.Empty(pantalla.Sucursales);
    }
}
