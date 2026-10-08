using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ConsultaTurnoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Recarga_FallidaConservaSaldo_YAusenciaExitosaLimpiaTurno(bool arqueo)
    {
        var mediador = Substitute.For<IMediator>();
        var turno = new TurnoCajaDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new DateTime(2026, 10, 7, 8, 0, 0), "operador", 500m, 650m, "Abierto",
            null, null, null, null, []);
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        using var navegacion = new NavigationStore();
        ConsultaTurnoViewModelBase vm = arqueo
            ? new CajaArqueoViewModel(mediador, new SesionActual(), navegacion)
            : new VentanillaViewModel(mediador, new SesionActual(), navegacion);
        await vm.CargaActual;
        Assert.Same(turno, vm.TurnoAbierto);
        async Task Recargar()
        {
            if (vm is CajaArqueoViewModel caja) await caja.RecargarCommand.ExecuteAsync(null);
            else if (vm is VentanillaViewModel tablero) await tablero.RefrescarCommand.ExecuteAsync(null);
        }

        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Fallido(new DomainError("CONSULTA", "No disponible")));
        await Recargar();
        Assert.Same(turno, vm.TurnoAbierto);
        Assert.Equal(650m, vm.TurnoAbierto!.SaldoSistema);
        Assert.True(vm.HayErrorCarga);
        Assert.False(vm.PuedeEditar);
        Assert.False(vm.MostrarSinTurno);
        Assert.False(vm.IsBusy);

        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        await Recargar();
        Assert.Null(vm.TurnoAbierto);
        Assert.False(vm.HayErrorCarga);
        Assert.True(vm.MostrarSinTurno);
        Assert.True(vm.PuedeEditar);
    }
}
