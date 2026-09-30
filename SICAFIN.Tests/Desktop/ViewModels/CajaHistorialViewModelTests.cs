using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CajaHistorialViewModelTests
{
    private static TurnoCajaDto Turno(DateTime apertura, string abiertoPor = "cajero1") => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: apertura, AbiertoPor: abiertoPor,
        SaldoInicial: 500m, SaldoSistema: 650m, Estado: "Cerrado",
        CierreEn: apertura.AddHours(8), CerradoPor: "cajero1", SaldoConteo: 650m, Diferencia: 0m,
        Movimientos:
        [
            new MovimientoCajaDto("Entrada", 150m, 150m, apertura.AddHours(1), "Depósito", "cajero1"),
            new MovimientoCajaDto("Salida", 50m, -50m, apertura.AddHours(2), "Retiro", "cajero1"),
        ]);

    private static CajaHistorialViewModel CrearHistorial(
        IMediator mediador, NavigationStore navigationStore, IReadOnlyList<TurnoCajaDto>? turnos = null)
    {
        mediador.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso(turnos ?? []));
        return new CajaHistorialViewModel(mediador, new SesionActual(), navigationStore);
    }

    private static async Task EsperarTurnosAsync(CajaHistorialViewModel vm, NavigationStore navigationStore)
    {
        for (int i = 0;
             i < 200 && vm.Turnos.Count == 0 && string.IsNullOrEmpty(navigationStore.NotificationMessage);
             i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Cargar_SinTurnos_InformaVacio()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore, turnos: []);
        await EsperarTurnosAsync(vm, navigationStore);

        Assert.Empty(vm.Turnos);
        Assert.Equal("No hay turnos registrados en este equipo.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task Cargar_ConTurnos_OrdenaPorAperturaDescendente()
    {
        var viejo = Turno(new DateTime(2026, 9, 20, 8, 0, 0));
        var nuevo = Turno(new DateTime(2026, 9, 28, 8, 0, 0));
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore, [viejo, nuevo]);
        await EsperarTurnosAsync(vm, navigationStore);

        Assert.Equal(2, vm.Turnos.Count);
        Assert.Equal(nuevo.Id, vm.Turnos[0].Id);
    }

    [Fact]
    public async Task SeleccionarTurno_PueblaMovimientosOrdenados()
    {
        var turno = Turno(new DateTime(2026, 9, 28, 8, 0, 0));
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore, [turno]);
        await EsperarTurnosAsync(vm, navigationStore);
        vm.TurnoSeleccionado = vm.Turnos[0];

        Assert.Equal(2, vm.Movimientos.Count);
        Assert.Equal("Salida", vm.Movimientos[0].Tipo);
    }

    [Fact]
    public void LimpiarFiltro_ReiniciaCajaFiltro()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore);
        vm.CajaFiltroId = Guid.NewGuid();

        vm.LimpiarFiltroCommand.Execute(null);

        Assert.Null(vm.CajaFiltroId);
    }

    [Fact]
    public async Task Turnos_PaginaOchoTurnos_DeDiez()
    {
        var turnos = Enumerable.Range(1, 10)
            .Select(i => Turno(new DateTime(2026, 9, i, 8, 0, 0)))
            .ToList();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore, turnos);
        await EsperarTurnosAsync(vm, navigationStore);

        Assert.Equal(10, vm.TotalItems);
        Assert.Equal(2, vm.TotalPages);
        Assert.Equal(8, vm.DisplayedItems.Count);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(2, vm.DisplayedItems.Count);
    }

    [Fact]
    public async Task Turnos_Busqueda_FiltraPorCajero()
    {
        var turnos = Enumerable.Range(1, 9)
            .Select(i => Turno(new DateTime(2026, 9, i, 8, 0, 0)))
            .ToList();
        turnos.Add(Turno(new DateTime(2026, 9, 28, 8, 0, 0), abiertoPor: "cajero2"));
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore, turnos);
        await EsperarTurnosAsync(vm, navigationStore);

        vm.SearchText = "cajero2";

        Assert.Equal(1, vm.TotalItems);
        Assert.Equal("cajero2", vm.DisplayedItems[0].AbiertoPor);
    }

    [Fact]
    public async Task Turnos_MuchasPaginas_VentanaMaximoCincoBotones()
    {
        var turnos = Enumerable.Range(1, 50)
            .Select(i => Turno(new DateTime(2026, 9, (i % 28) + 1, 8, 0, 0)))
            .ToList();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearHistorial(mediador, navigationStore, turnos);
        await EsperarTurnosAsync(vm, navigationStore);

        Assert.Equal(7, vm.TotalPages);
        Assert.True(vm.PageNumbers.Count <= 5);
    }
}
