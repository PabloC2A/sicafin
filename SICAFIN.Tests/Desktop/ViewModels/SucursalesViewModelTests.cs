using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class SucursalesViewModelTests
{
    private static SucursalDto Matriz() => new(
        Id: Guid.NewGuid(), Nombre: "Matriz", Codigo: "01",
        Calle: null, Ciudad: "Quito", Provincia: "Pichincha",
        Activa: true, PadreId: null, EsMatriz: true);

    private static SucursalesViewModel CrearSucursales(
        IMediator mediador, NavigationStore navigationStore, IReadOnlyList<SucursalDto>? sucursales = null)
    {
        mediador.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso(sucursales ?? []));
        return new SucursalesViewModel(mediador, new SesionActual(), navigationStore, Substitute.For<IDialogService>());
    }

    [Fact]
    public async Task Crear_SinDatos_MuestraErroresInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSucursales(mediador, navigationStore);
        vm.NuevaNombre = string.Empty;
        vm.NuevaCodigo = string.Empty;

        await vm.CrearCommand.ExecuteAsync(null);

        Assert.Equal(
            "El campo nombre es obligatorio.",
            Assert.Single(vm.GetErrors("NuevaNombre")));
        Assert.Equal(
            "El campo código es obligatorio.",
            Assert.Single(vm.GetErrors("NuevaCodigo")));
        Assert.False(vm.CrearCommand.CanExecute(null));
    }

    [Fact]
    public async Task Crear_Valida_LimpiaFormularioYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CrearSucursal>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearSucursales(mediador, navigationStore, [Matriz()]);
        vm.NuevaNombre = "Agencia Sur";
        vm.NuevaCodigo = "02";

        await vm.CrearCommand.ExecuteAsync(null);

        Assert.Contains("creada", navigationStore.NotificationMessage, StringComparison.Ordinal);
        Assert.Equal(string.Empty, vm.NuevaNombre);
        Assert.Equal(string.Empty, vm.NuevaCodigo);
    }

    [Fact]
    public async Task Subordinar_SinSeleccion_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSucursales(mediador, navigationStore);
        vm.SubordinarSucursalId = Guid.Empty;

        await vm.SubordinarCommand.ExecuteAsync(null);

        Assert.Equal("Seleccione la agencia a subordinar.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task Subordinar_Valida_ConfirmaJerarquia()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SubordinarSucursal>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearSucursales(mediador, navigationStore, [Matriz()]);
        vm.SubordinarSucursalId = Guid.NewGuid();

        await vm.SubordinarCommand.ExecuteAsync(null);

        Assert.Equal("Jerarquía de la agencia actualizada.", navigationStore.NotificationMessage);
    }
}
