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

public sealed class UsuariosViewModelTests
{
    [Fact]
    public void NuevoUsuario_AbreModalYCancelaSinConservarClave()
    {
        using var nav = new NavigationStore();
        var vm = CrearUsuarios(Substitute.For<IMediator>(), nav);
        vm.AlternarFormularioCommand.Execute(null);
        var dialogo = Assert.IsType<UsuarioRegistroViewModel>(nav.CurrentModalViewModel);
        Assert.Same(vm, dialogo.Padre);
        vm.Clave = "ClaveDePrueba";
        dialogo.CancelarCommand.Execute(null);
        Assert.Null(nav.CurrentModalViewModel);
        Assert.Empty(vm.Clave);
        vm.AlternarFormularioCommand.Execute(null);
        Assert.IsType<UsuarioRegistroViewModel>(nav.CurrentModalViewModel);
    }
    private static RolAsignableDto RolCajero() => new(Guid.NewGuid(), "Cajero");

    private static UsuarioDto Usuario(Guid? rolId = null) => new(
        Id: Guid.NewGuid(), Codigo: "cajero1", Nombres: "Carla Cajera",
        RolId: rolId ?? Guid.NewGuid(), Rol: "Cajero",
        Activo: true, Bloqueado: false, UltimoAcceso: null, CreadoEn: DateTime.UtcNow) { PuedeAdministrar = true };

    private static UsuariosViewModel CrearUsuarios(
        IMediator mediador, NavigationStore navigationStore,
        IReadOnlyList<UsuarioDto>? usuarios = null, IReadOnlyList<RolAsignableDto>? roles = null)
    {
        mediador.Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<UsuarioDto>>.Exitoso(usuarios ?? []));
        mediador.Send(Arg.Any<ListarRolesAsignables>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<RolAsignableDto>>.Exitoso(roles ?? []));
        return new UsuariosViewModel(mediador, ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios), navigationStore);
    }

    private static async Task EsperarCargaAsync(UsuariosViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Usuarios.Count == 0 && vm.Roles.Count == 0; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Cargar_PueblaUsuariosYRoles()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore, [Usuario()], [RolCajero()]);
        await EsperarCargaAsync(vm);

        Assert.Single(vm.Usuarios);
        Assert.Single(vm.Roles);
    }

    [Fact]
    public async Task Registrar_DatosVacios_MuestraErroresInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Escriba código.",
            Assert.Single(vm.GetErrors("Codigo")));
        Assert.Equal(
            "Escriba nombres.",
            Assert.Single(vm.GetErrors("Nombres")));
        Assert.False(vm.RegistrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Registrar_ClaveCorta_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore);
        vm.Codigo = "cajero2";
        vm.Nombres = "Juan";
        vm.Clave = "123";

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "La contraseña inicial debe tener mínimo 6 caracteres.",
            Assert.Single(vm.GetErrors("Clave")));
    }

    [Fact]
    public async Task Registrar_SinRol_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore);
        vm.Codigo = "cajero2";
        vm.Nombres = "Juan";
        vm.Clave = "secreta123";

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija el rol del usuario.",
            Assert.Single(vm.GetErrors("RolId")));
    }

    [Fact]
    public async Task Registrar_Valido_ConfirmaAlta()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RegistrarUsuario>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore, roles: [RolCajero()]);
        await EsperarCargaAsync(vm);
        vm.Codigo = "cajero2";
        vm.Nombres = "Juan";
        vm.Clave = "secreta123";
        vm.RolId = vm.Roles[0].Id;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("registrado correctamente", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AsignarRolPropio_TrasGuardarSolicitaCerrarSesion()
    {
        var mediator = Substitute.For<IMediator>();
        var usuario = Usuario();
        var rol = RolCajero();
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(usuario.Id, usuario.Codigo, usuario.Nombres, usuario.RolId,
            usuario.Rol, [SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios], DateTime.UtcNow));
        mediator.Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<UsuarioDto>>.Exitoso([usuario]));
        mediator.Send(Arg.Any<ListarRolesAsignables>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<RolAsignableDto>>.Exitoso([rol]));
        mediator.Send(Arg.Any<AsignarRol>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(usuario.Id));
        using var nav = new NavigationStore();
        bool cierre = false;
        nav.CierreSesionSolicitado += () => cierre = true;
        var vm = new UsuariosViewModel(mediator, sesion, nav);
        await EsperarCargaAsync(vm);
        vm.UsuarioSeleccionado = usuario;
        vm.RolId = rol.Id;

        await vm.AsignarRolCommand.ExecuteAsync(null);
        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains("cerrará su sesión", confirmacion.Message);
        confirmacion.ConfirmCommand.Execute(null);
        for (int i = 0; i < 100 && !cierre; i++) await Task.Delay(10);
        Assert.True(cierre);
        await mediator.Received(1).Send(Arg.Is<AsignarRol>(x => x.UsuarioId == usuario.Id && x.RolId == rol.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bloquear_SinSeleccion_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore);

        await vm.BloquearCommand.ExecuteAsync(null);

        Assert.Equal("Elija un usuario.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Desactivar_PideConfirmacionPeligrosa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearUsuarios(mediador, navigationStore, [Usuario()]);
        await EsperarCargaAsync(vm);
        vm.UsuarioSeleccionado = vm.Usuarios[0];

        await vm.DesactivarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }
}
