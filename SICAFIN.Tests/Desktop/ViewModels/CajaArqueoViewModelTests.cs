using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CajaArqueoViewModelTests
{
    private static TurnoCajaDto Turno(decimal saldo = 650m) => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0), AbiertoPor: "cajero1",
        SaldoInicial: 500m, SaldoSistema: saldo, Estado: "Abierto",
        CierreEn: null, CerradoPor: null, SaldoConteo: null, Diferencia: null,
        Movimientos: []);

    private static CajaArqueoViewModel CrearArqueo(
        IMediator mediador, NavigationStore navigationStore, TurnoCajaDto? turno)
    {
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        return new CajaArqueoViewModel(mediador, CajaCalidadFase10Datos.Sesion(), navigationStore);
    }

    [Fact]
    public void DiferenciaTexto_SinConteo_PideConteo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearArqueo(mediador, navigationStore, Turno());

        Assert.Equal("Ingrese el conteo físico para comparar.", vm.DiferenciaTexto);
    }

    [Fact]
    public void DiferenciaTexto_ArqueoCuadrado_ConfirmaSinDiferencias()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearArqueo(mediador, navigationStore, Turno(saldo: 650m));
        vm.TurnoAbierto = Turno(saldo: 650m);
        vm.ConteoFisico = 650m;

        Assert.Equal(0m, vm.Diferencia);
        Assert.Equal("Arqueo cuadrado, sin diferencias.", vm.DiferenciaTexto);
    }

    [Fact]
    public void DiferenciaTexto_ConFaltante_IndicaFaltante()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearArqueo(mediador, navigationStore, Turno(saldo: 650m));
        vm.TurnoAbierto = Turno(saldo: 650m);
        vm.ConteoFisico = 600m;

        Assert.Equal(-50m, vm.Diferencia);
        Assert.Contains("falta dinero en caja", vm.DiferenciaTexto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cerrar_SinTurno_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearArqueo(mediador, navigationStore, turno: null);
        vm.ConteoFisico = 500m;

        await vm.CerrarCommand.ExecuteAsync(null);

        Assert.Equal("No hay turno abierto para cerrar.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Cerrar_SinConteo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearArqueo(mediador, navigationStore, Turno());
        vm.TurnoAbierto = Turno();

        await vm.CerrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Ingrese el conteo físico del efectivo en caja.",
            Assert.Single(vm.GetErrors("ConteoFisico")));
        Assert.False(vm.CerrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cerrar_Valido_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearArqueo(mediador, navigationStore, Turno());
        vm.TurnoAbierto = Turno();
        vm.ConteoFisico = 650m;

        await vm.CerrarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }
    [Theory]
    [InlineData(600, "Faltante", 50)]
    [InlineData(700, "Sobrante", 50)]
    [InlineData(650, "Sin diferencias", 0)]
    public void Comparacion_IdentificaDiferenciaSinDependerDelColor(decimal conteo, string estado, decimal diferencia)
    {
        using var navigation = new NavigationStore();
        var vm = CrearArqueo(Substitute.For<IMediator>(), navigation, Turno());
        vm.TurnoAbierto = Turno();
        vm.ConteoFisico = conteo;
        Assert.Equal(estado, vm.EstadoConteo);
        Assert.Equal(diferencia, vm.DiferenciaAbsoluta);
    }

    [Fact]
    public async Task Desglose_CopiarYEditar_AvisaDiferenciaSinCerrarTurno()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigation = new NavigationStore();
        var vm = CrearArqueo(mediador, navigation, Turno());
        vm.Denominaciones.Single(d => d.Valor == 100m).Cantidad = 2;
        vm.Denominaciones.Single(d => d.Valor == 0.25m).Cantidad = 4;
        vm.UsarTotalDenominacionesCommand.Execute(null);
        Assert.Equal(201m, vm.ConteoFisico);
        Assert.False(vm.DesgloseNoCoincide);
        vm.Denominaciones.Single(d => d.Valor == 100m).Cantidad = 3;
        Assert.True(vm.DesgloseNoCoincide);
        Assert.Equal(201m, vm.ConteoFisico);
        await mediador.DidNotReceive().Send(Arg.Any<CerrarTurno>(), Arg.Any<CancellationToken>());
    }

}
