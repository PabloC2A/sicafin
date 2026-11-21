using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CajaAperturaViewModelTests
{
    [Fact]
    public async Task CajaOcupada_InformaOperadorYNoOfreceOtraApertura()
    {
        var m = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var caja = Caja(); var cajero = Cajero();
        m.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([caja]));
        m.Send(Arg.Any<ListarPersonal>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<PersonalDto>>.Exitoso([cajero]));
        var turno = CajaCalidadFase10Datos.Turno() with { CajaId = caja.Id, OperadorUsuario = "mariana.ponce" };
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([turno]));
        var vm = new CajaAperturaViewModel(m, CajaCalidadFase10Datos.Sesion(), nav);
        try
        {
            await vm.CargaActual;
            vm.FondoInicial = 100m;
            Assert.True(vm.CajaOcupada);
            Assert.Contains("mariana.ponce", vm.EstadoCajaSeleccionada);
            Assert.False(vm.AbrirCommand.CanExecute(null));
            await vm.AbrirCommand.ExecuteAsync(null);
            Assert.False(nav.IsModalOpen);
            await m.DidNotReceive().Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>());
            m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([]));
            vm.RecargarCommand.Execute(null);
            await vm.CargaActual;
            Assert.False(vm.CajaOcupada);
            Assert.True(vm.AbrirCommand.CanExecute(null));
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public async Task ComprobarTurnosFalla_NoAsumeQueLaCajaEstaLibre()
    {
        var m = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = CrearApertura(m, nav);
        await vm.CargaActual;
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Fallido(DomainError.BusinessRule("No disponible")));
        vm.RecargarCommand.Execute(null);
        await vm.CargaActual;
        Assert.True(vm.HayErrorCarga);
        Assert.False(vm.AbrirCommand.CanExecute(null));
        vm.Desactivar();
    }
    [Fact]
    public async Task CatalogoFallido_NoPermiteAbrirAunqueSeAsignenCampos()
    {
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CajaDto>>.Fallido(DomainError.BusinessRule("No disponible")));
        mediator.Send(Arg.Any<ListarPersonal>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<PersonalDto>>.Exitoso([Cajero()]));
        using var nav = new NavigationStore();
        var vm = new CajaAperturaViewModel(mediator, CajaCalidadFase10Datos.Sesion(), nav);
        await vm.CargaActual;
        vm.CajaId = Guid.NewGuid();
        vm.FondoInicial = 100m;
        Assert.True(vm.HayErrorCarga);
        Assert.False(vm.AbrirCommand.CanExecute(null));
        await vm.AbrirCommand.ExecuteAsync(null);
        Assert.False(nav.IsModalOpen);
        await mediator.DidNotReceive().Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>());
    }
    private static CajaDto Caja() => new(
        Id: Guid.NewGuid(), Nombre: "Caja 01", Descripcion: null, SucursalId: Guid.NewGuid(),
        Activa: true, VigenteDesde: null, VigenteHasta: null);

    private static PersonalDto Cajero() => new(
        Id: Guid.NewGuid(), Nombres: "Carla", Apellidos: "Cajera", NombreCompleto: "Carla Cajera",
        Cedula: "0923456784", Celular: "0999999999", Email: null, SucursalId: Guid.NewGuid(),
        EsOficialCredito: false, Puesto: "Cajera", FechaIngreso: null, UsuarioId: null, Activo: true);

    private static CajaAperturaViewModel CrearApertura(IMediator mediador, NavigationStore navigationStore)
    {
        mediador.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([Caja()]));
        mediador.Send(Arg.Any<ListarPersonal>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<PersonalDto>>.Exitoso([Cajero()]));
        return new CajaAperturaViewModel(mediador, CajaCalidadFase10Datos.Sesion(), navigationStore);
    }

    private static async Task EsperarCatalogosAsync(CajaAperturaViewModel vm)
    {
        for (int i = 0; i < 200 && (vm.Cajas.Count == 0 || vm.Cajeros.Count == 0); i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Cargar_PreseleccionaPrimeraCajaYCajero()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore);
        await EsperarCatalogosAsync(vm);

        Assert.Single(vm.Cajas);
        Assert.Single(vm.Cajeros);
        Assert.NotEqual(Guid.Empty, vm.CajaId);
        Assert.NotEqual(Guid.Empty, vm.CajeroId);
    }

    [Fact]
    public async Task Abrir_SinCaja_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore);
        await EsperarCatalogosAsync(vm);
        vm.CajaId = Guid.Empty;
        vm.CajeroId = Guid.NewGuid();
        vm.FondoInicial = 500m;

        await vm.AbrirCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija un equipo de caja para abrir el turno.",
            Assert.Single(vm.GetErrors("CajaId")));
        Assert.False(vm.AbrirCommand.CanExecute(null));
    }

    [Fact]
    public async Task Abrir_FondoVacioMuestraErrorYCeroPermiteRevisar()
    {
        var mediador = Substitute.For<IMediator>();
        using var navegacion = new NavigationStore();
        var vm = CrearApertura(mediador, navegacion);
        await vm.CargaActual;

        await vm.AbrirCommand.ExecuteAsync(null);

        Assert.Equal("Ingrese el fondo inicial de la caja.",
            Assert.Single(vm.GetErrors(nameof(CajaAperturaViewModel.FondoInicial))));
        Assert.False(navegacion.IsModalOpen);

        vm.FondoInicial = 0m;
        Assert.True(vm.AbrirCommand.CanExecute(null));
        await vm.AbrirCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navegacion.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Abrir_FondoNegativo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore);
        await EsperarCatalogosAsync(vm);
        vm.FondoInicial = -50m;

        await vm.AbrirCommand.ExecuteAsync(null);

        Assert.Equal(
            "El fondo inicial no puede ser negativo.",
            Assert.Single(vm.GetErrors("FondoInicial")));
    }

    [Fact]
    public async Task Abrir_Valido_ConfirmaApertura()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore);
        await EsperarCatalogosAsync(vm);
        vm.FondoInicial = 500m;

        await vm.AbrirCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Contains("Turno abierto correctamente", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Abrir_ErrorNegocio_MuestraMensaje()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("TURNO_ABIERTO", "Ya tiene un turno abierto.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore);
        await EsperarCatalogosAsync(vm);
        vm.FondoInicial = 500m;

        await vm.AbrirCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Equal("Ya tiene un turno abierto.", navigationStore.MensajeNotificacion);
    }
}
