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

public sealed class SocioEditarViewModelTests
{
    [Fact]
    public void FechaInvalida_ImpideGuardarHastaCorregir()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = CrearEdicion(mediador, nav);
        vm.FechaNacimientoInvalida = true;
        Assert.False(vm.GuardarCommand.CanExecute(null));
        vm.FechaNacimientoInvalida = false;
        Assert.True(vm.GuardarCommand.CanExecute(null));
    }
    private static ClienteDto Cliente() => new(
        Id: Guid.NewGuid(), NumeroCliente: "CLI-01-000042", NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula", Nombres: "María", Apellidos: "Pérez",
        NombreCompleto: "María Pérez", FechaNacimiento: null, Genero: "Femenino", Estado: "Activo",
        Calle: "Av. 10 de Agosto", Numero: "123", Ciudad: "Quito", Provincia: "Pichincha",
        Telefono: null, Email: null, Celular: "0999999999", SucursalId: Guid.NewGuid(), OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5), Observaciones: null,
        FechaAprobacion: null, AprobadoPorUsuarioId: null, FechaRechazo: null,
        RechazadoPorUsuarioId: null, MotivoRechazo: null, FechaCierre: null,
        CerradoPorUsuarioId: null, MotivoCierre: null, Historial: [],
        Identificadores: [], Direcciones: [], Familiares: [],
        CreadoEn: DateTime.UtcNow);

    private static SocioEditarViewModel CrearEdicion(
        IMediator mediador, NavigationStore navigationStore, ClienteDto? cliente = null)
    {
        mediador.Send(Arg.Any<ConsultarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ClienteDto>.Exitoso(cliente ?? Cliente()));
        return new SocioEditarViewModel(mediador, new SesionActual(), navigationStore);
    }

    private static async Task EsperarCargaAsync(SocioEditarViewModel vm)
    {
        for (int i = 0; i < 200 && vm.SocioId is null; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Cargar_PueblaFormularioConDatosDelSocio()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearEdicion(mediador, navigationStore, cliente);
        vm.Cargar(cliente.Id);
        await EsperarCargaAsync(vm);

        Assert.Equal(cliente.Id, vm.SocioId);
        Assert.Equal("María", vm.Nombres);
        Assert.Equal("Pérez", vm.Apellidos);
        Assert.Equal("Cédula: 1710034065", vm.Documento);
    }

    [Fact]
    public async Task Guardar_SinSocioCargado_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearEdicion(mediador, navigationStore);
        vm.Nombres = "María";
        vm.Apellidos = "Pérez";

        await vm.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("Elija un socio primero.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Guardar_SinNombres_MuestraErrorInline()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearEdicion(mediador, navigationStore, cliente);
        vm.Cargar(cliente.Id);
        await EsperarCargaAsync(vm);
        vm.Nombres = "   ";

        await vm.GuardarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Escriba nombres.",
            Assert.Single(vm.GetErrors("Nombres")));
        Assert.Empty(vm.GetErrors("Apellidos"));
    }

    [Fact]
    public async Task Guardar_BotonSeDeshabilitaConErroresYSeRehabilitaAlCorregir()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearEdicion(mediador, navigationStore, cliente);
        vm.Cargar(cliente.Id);
        await EsperarCargaAsync(vm);
        vm.Nombres = "   ";

        await vm.GuardarCommand.ExecuteAsync(null);

        Assert.False(vm.GuardarCommand.CanExecute(null));

        vm.Nombres = "María";

        Assert.True(vm.GuardarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Guardar_Valido_ConfirmaActualizacion()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(cliente.Id));
        using var navigationStore = new NavigationStore();
        var vm = CrearEdicion(mediador, navigationStore, cliente);
        vm.Cargar(cliente.Id);
        await EsperarCargaAsync(vm);

        await vm.GuardarCommand.ExecuteAsync(null);

        Assert.Contains("actualizado correctamente", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guardar_ErrorNegocio_MuestraMensaje()
    {
        var cliente = Cliente();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ActualizarCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("EMAIL_DUPLICADO", "El correo ya está en uso.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearEdicion(mediador, navigationStore, cliente);
        vm.Cargar(cliente.Id);
        await EsperarCargaAsync(vm);

        await vm.GuardarCommand.ExecuteAsync(null);

        Assert.Equal("El correo ya está en uso.", navigationStore.MensajeNotificacion);
    }
}
