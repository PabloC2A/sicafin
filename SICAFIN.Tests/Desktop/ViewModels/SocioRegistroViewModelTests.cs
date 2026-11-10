using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class SocioRegistroViewModelTests
{
    [Fact]
    public void FechaInvalida_ImpideAvanzarYRegistrarHastaCorregir()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = CrearRegistro(mediador, nav);
        CompletarDatos(vm);
        vm.FechaNacimientoInvalida = true;
        Assert.False(vm.ValidadorPaso(0));
        Assert.False(vm.RegistrarCommand.CanExecute(null));
        vm.FechaNacimientoInvalida = false;
        Assert.True(vm.ValidadorPaso(0));
    }
    private static SucursalDto Matriz() => new(
        Id: Guid.NewGuid(), Nombre: "Matriz", Codigo: "01",
        Calle: null, Ciudad: "Quito", Provincia: "Pichincha",
        Activa: true, PadreId: null, EsMatriz: true);

    private static SocioRegistroViewModel CrearRegistro(
        IMediator mediador, NavigationStore navigationStore, IReadOnlyList<SucursalDto>? sucursales = null)
    {
        mediador.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso(sucursales ?? [Matriz()]));
        mediador.Send(Arg.Any<VerificarDocumentoDisponible>(), Arg.Any<CancellationToken>()).Returns(Resultado<bool>.Exitoso(true));
        return new SocioRegistroViewModel(mediador, new SesionActual(), navigationStore);
    }

    private static async Task EsperarSucursalesAsync(SocioRegistroViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Sucursales.Count == 0; i++)
        {
            await Task.Delay(25);
        }
    }

    private static void CompletarDatos(SocioRegistroViewModel vm)
    {
        vm.NumeroDocumento = "1710034065";
        vm.Nombres = "María";
        vm.Apellidos = "Pérez";
    }

    [Fact]
    public async Task CargarSucursales_SeleccionaMatrizPorDefecto()
    {
        var matriz = Matriz();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore, [matriz]);
        await EsperarSucursalesAsync(vm);

        Assert.Single(vm.Sucursales);
        Assert.Equal(matriz.Id, vm.SucursalId);
    }

    [Fact]
    public async Task Registrar_DatosVacios_MuestraErroresInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Escriba número de documento.",
            Assert.Single(vm.GetErrors("NumeroDocumento")));
        Assert.Equal(
            "Escriba nombres.",
            Assert.Single(vm.GetErrors("Nombres")));
        Assert.Equal(
            "Escriba apellidos.",
            Assert.Single(vm.GetErrors("Apellidos")));
        await mediador.DidNotReceive().Send(Arg.Any<RegistrarCliente>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_SinSucursal_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore, sucursales: []);
        await EsperarSucursalesAsync(vm);
        CompletarDatos(vm);
        vm.SucursalId = Guid.Empty;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija la sucursal.",
            Assert.Single(vm.GetErrors("SucursalId")));
    }

    [Fact]
    public async Task ValidadorPaso_ValidaPorEtapaDelWizard()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore, sucursales: []);

        Assert.False(vm.ValidadorPaso(0));

        CompletarDatos(vm);

        Assert.True(vm.ValidadorPaso(0));
        Assert.False(vm.ValidadorPaso(1));

        await Task.CompletedTask;
    }

    [Fact]
    public async Task Registrar_BotonSeDeshabilitaConErroresYSeRehabilitaAlCorregir()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore);
        await EsperarSucursalesAsync(vm);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.False(vm.RegistrarCommand.CanExecute(null));

        CompletarDatos(vm);

        Assert.True(vm.RegistrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Registrar_Exito_ConfirmaAlta()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore);
        await EsperarSucursalesAsync(vm);
        CompletarDatos(vm);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal("Socio registrado exitosamente con estado Pendiente.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Registrar_ErrorNegocio_MuestraMensaje()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("CLIENTE_DUPLICADO",
                "Ya existe un socio con ese documento.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearRegistro(mediador, navigationStore);
        await EsperarSucursalesAsync(vm);
        CompletarDatos(vm);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal("Ya existe un socio con ese documento.", navigationStore.MensajeNotificacion);
    }
}
