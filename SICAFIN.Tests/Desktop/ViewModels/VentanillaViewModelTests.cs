using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class VentanillaViewModelTests
{
    private static TurnoCajaDto TurnoAbierto() => new(
        Id: Guid.NewGuid(),
        CajaId: Guid.NewGuid(),
        PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0),
        AbiertoPor: "cajero1",
        SaldoInicial: 500m,
        SaldoSistema: 650m,
        Estado: "Abierto",
        CierreEn: null,
        CerradoPor: null,
        SaldoConteo: null,
        Diferencia: null,
        Movimientos:
        [
            new MovimientoCajaDto("Entrada", 150m, 150m, new DateTime(2026, 9, 28, 9, 0, 0), "Depósito", "cajero1"),
        ]);

    private static VentanillaViewModel CrearViewModel(
        IMediator mediador, NavigationStore navigationStore, TurnoCajaDto? turno)
    {
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        return new VentanillaViewModel(mediador, CajaCalidadFase10Datos.Sesion(), navigationStore);
    }

    private static async Task EsperarCargaAsync(VentanillaViewModel vm, bool conTurno)
    {
        for (int i = 0; i < 200 && (vm.TurnoAbierto is not null) != conTurno; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Cargar_ConTurnoAbierto_MuestraEstadoMovimientosYSaldo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, TurnoAbierto());
        await EsperarCargaAsync(vm, conTurno: true);

        Assert.True(vm.HayTurnoAbierto);
        Assert.Contains("Turno abierto", vm.EstadoTexto, StringComparison.Ordinal);
        Assert.Contains("Saldo $", vm.EstadoTexto, StringComparison.Ordinal);
        Assert.Single(vm.Movimientos);
    }

    [Fact]
    public async Task RegistrarMovimiento_SinTurno_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, turno: null);
        vm.MontoMovimiento = 100m;

        await vm.RegistrarMovimientoCommand.ExecuteAsync(null);

        Assert.Equal("No hay turno abierto. Abra la ventanilla primero.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task RegistrarMovimiento_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, TurnoAbierto());
        await EsperarCargaAsync(vm, conTurno: true);
        vm.MontoMovimiento = 0m;

        await vm.RegistrarMovimientoCommand.ExecuteAsync(null);

        Assert.Equal(
            "El monto debe ser mayor a $ 0.00.",
            Assert.Single(vm.GetErrors("MontoMovimiento")));
        Assert.False(vm.RegistrarMovimientoCommand.CanExecute(null));
    }

    [Fact]
    public async Task RegistrarMovimiento_AjusteSinDescripcion_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, TurnoAbierto());
        await EsperarCargaAsync(vm, conTurno: true);
        vm.TipoMovimiento = "Ajuste";
        vm.MontoMovimiento = 10m;

        await vm.RegistrarMovimientoCommand.ExecuteAsync(null);

        Assert.Equal(
            "El ajuste exige descripción firmada obligatoria.",
            Assert.Single(vm.GetErrors("DescripcionMovimiento")));
    }

    [Fact]
    public async Task RegistrarMovimiento_Exito_LimpiaCamposYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarMovimientoTurno>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, TurnoAbierto());
        await EsperarCargaAsync(vm, conTurno: true);
        vm.TipoMovimiento = "Entrada";
        vm.MontoMovimiento = 150m;
        vm.DescripcionMovimiento = "Fondo";

        await vm.RegistrarMovimientoCommand.ExecuteAsync(null);

        Assert.Contains("registrado", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Null(vm.MontoMovimiento);
        Assert.Null(vm.DescripcionMovimiento);
    }

    [Fact]
    public async Task RegistrarMovimiento_ErrorNegocio_MuestraMensaje()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarMovimientoTurno>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("TURNO_CERRADO", "El turno ya fue cerrado.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, TurnoAbierto());
        await EsperarCargaAsync(vm, conTurno: true);
        vm.MontoMovimiento = 50m;

        await vm.RegistrarMovimientoCommand.ExecuteAsync(null);

        Assert.Equal("El turno ya fue cerrado.", navigationStore.MensajeNotificacion);
    }
}
