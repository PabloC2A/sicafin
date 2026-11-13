using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class RolesViewModelTests
{
    private static RolDto Rol() => new(
        Id: Guid.NewGuid(), Nombre: "Cajero", Descripcion: null,
        Permisos: ["Ahorros.Operar"], Activo: true);

    private static RolesViewModel CrearRoles(
        IMediator mediador, NavigationStore navigationStore, IReadOnlyList<RolDto>? roles = null)
    {
        mediador.Send(Arg.Any<ListarRoles>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<RolDto>>.Exitoso(roles ?? []));
        return new RolesViewModel(mediador, ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.AdminRoles), navigationStore);
    }

    [Fact]
    public async Task CrearRol_SinNombre_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRoles(mediador, navigationStore);
        vm.NombreRol = "   ";
        vm.Permisos[0].Seleccionado = true;

        await vm.CrearRolCommand.ExecuteAsync(null);

        Assert.Equal(
            "Escriba el nombre del rol.",
            Assert.Single(vm.GetErrors("NombreRol")));
        Assert.False(vm.CrearRolCommand.CanExecute(null));
    }

    [Fact]
    public async Task CrearRol_SinPermisos_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRoles(mediador, navigationStore);
        vm.NombreRol = "Supervisor";

        await vm.CrearRolCommand.ExecuteAsync(null);

        Assert.Equal(
            "Marque al menos un permiso.",
            Assert.Single(vm.GetErrors("Permisos")));
        Assert.Equal("Marque al menos un permiso.", vm.ErrorPermisos);
    }

    [Fact]
    public async Task CrearRol_Valido_LimpiaFormularioYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CrearRol>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearRoles(mediador, navigationStore);
        vm.MostrarFormulario = true;
        vm.NombreRol = "Supervisor";
        vm.Permisos[0].Seleccionado = true;

        await vm.CrearRolCommand.ExecuteAsync(null);

        Assert.Contains("creado correctamente", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.False(vm.MostrarFormulario);
        Assert.Equal(string.Empty, vm.NombreRol);
    }

    [Fact]
    public void RolSeleccionado_PueblaPermisosDelSeleccionado()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRoles(mediador, navigationStore, [Rol()]);
        vm.RolSeleccionado = Rol();

        Assert.Equal(["Ahorros.Operar"], vm.PermisosDelSeleccionado);
    }

    [Fact]
    public async Task DesactivarRol_SinSeleccion_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRoles(mediador, navigationStore);

        await vm.DesactivarRolCommand.ExecuteAsync(null);

        Assert.Equal("Elija un rol.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task DesactivarRol_ConSeleccion_PideConfirmacionPeligrosa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearRoles(mediador, navigationStore, [Rol()]);
        vm.RolSeleccionado = Rol();

        await vm.DesactivarRolCommand.ExecuteAsync(null);

        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        Assert.Contains("reasignar", dialogo.Message, StringComparison.OrdinalIgnoreCase);
    }
    [Fact]
    public void BuscarPermisos_NoPierdeSeleccionDelNuevoRol()
    {
        using var navigation = new NavigationStore();
        var vm = CrearRoles(Substitute.For<IMediator>(), navigation);
        var seleccionado = vm.Permisos.Single(p => p.Nombre == "clientes.crear");
        seleccionado.Seleccionado = true;
        vm.BusquedaPermisos = "Entregar";
        var visibles = vm.GruposPermisos.SelectMany(g => g.OpcionesVisibles).ToList();
        Assert.Equal("creditos.desembolsar", Assert.Single(visibles).Nombre);
        Assert.True(seleccionado.Seleccionado);
        Assert.Equal("1 permiso seleccionado", vm.ResumenSeleccion);
        vm.BusquedaPermisos = string.Empty;
        Assert.Contains(seleccionado, vm.GruposPermisos.SelectMany(g => g.OpcionesVisibles));
    }

    [Fact]
    public async Task BuscarPermisos_ConsultaRol_NoModificaAutorizaciones()
    {
        var mediator = Substitute.For<IMediator>();
        using var navigation = new NavigationStore();
        var vm = CrearRoles(mediator, navigation);
        var rol = new RolDto(Guid.NewGuid(), "Oficial", null, ["clientes.consultar", "creditos.solicitar"], true);
        vm.RolSeleccionado = rol;
        vm.BusquedaPermisos = "Socios";
        Assert.Equal("clientes.consultar", Assert.Single(Assert.Single(vm.GruposDelSeleccionado).Items));
        Assert.Equal(2, rol.Permisos.Count);
        Assert.DoesNotContain(vm.Permisos, p => p.Seleccionado);
        await mediator.DidNotReceive().Send(Arg.Any<CrearRol>(), Arg.Any<CancellationToken>());
        await mediator.DidNotReceive().Send(Arg.Any<DesactivarRol>(), Arg.Any<CancellationToken>());
    }

}
