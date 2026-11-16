using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AdministracionCalidadFase4Tests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CargaDeUsuariosAnterior_NoPublicaDatosNiErroresEnOtraSesion(bool fallo)
    {
        var m = Substitute.For<IMediator>(); var rol = SeguridadFase4Datos.Rol(); var usuario = SeguridadFase4Datos.Usuario();
        SeguridadFase4Datos.Preparar(m, usuario, rol);
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<UsuarioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var nav = new NavigationStore(); var sesion = SeguridadFase4Datos.Sesion();
        var vm = new UsuariosViewModel(m, sesion, nav); nav.CurrentViewModel = vm;
        sesion.Iniciar(sesion.Sesion! with { });
        if (fallo) respuesta.SetException(new IOException("Error de la consulta anterior"));
        else respuesta.SetResult(Resultado<IReadOnlyList<UsuarioDto>>.Exitoso([usuario]));
        await vm.CargaActual;
        Assert.Empty(vm.Usuarios); Assert.Empty(vm.Roles);
        Assert.Contains("sesión cambió", vm.ErrorConsulta, StringComparison.Ordinal);
        Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmacionDeRolAnterior_NoSeEjecutaTrasSalirOReingresar(bool otraSesion)
    {
        var m = Substitute.For<IMediator>(); var rol = SeguridadFase4Datos.Rol(); SeguridadFase4Datos.Preparar(m, SeguridadFase4Datos.Usuario(), rol);
        using var nav = new NavigationStore(); var sesion = SeguridadFase4Datos.Sesion();
        var vm = new RolesViewModel(m, sesion, nav); await vm.CargaActual;
        vm.RolSeleccionado = Assert.Single(vm.Roles);
        await vm.DesactivarRolCommand.ExecuteAsync(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (otraSesion) sesion.Iniciar(sesion.Sesion! with { });
        else { vm.Desactivar(); vm.Activar(); }
        dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), call => call.GetArguments().FirstOrDefault() is DesactivarRol);
    }

    [Fact]
    public async Task CambioDeRolPropioTardio_NoCierraUnaSesionNueva()
    {
        var sesion = SeguridadFase4Datos.Sesion(); var usuario = SeguridadFase4Datos.Usuario(sesion.Id); var rol = SeguridadFase4Datos.Rol();
        var m = Substitute.For<IMediator>(); SeguridadFase4Datos.Preparar(m, usuario, rol);
        var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<AsignarRol>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var nav = new NavigationStore(); var cierres = 0; nav.CierreSesionSolicitado += () => cierres++;
        var vm = new UsuariosViewModel(m, sesion, nav); await vm.CargaActual;
        nav.CurrentViewModel = vm;
        vm.UsuarioSeleccionado = usuario; vm.RolId = rol.Id;
        await vm.AsignarRolCommand.ExecuteAsync(null);
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        Assert.True(vm.Ocupado);
        sesion.Iniciar(sesion.Sesion! with { });
        respuesta.SetResult(Resultado<Guid>.Exitoso(usuario.Id));
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (vm.Ocupado) await Task.Delay(5, limite.Token);
        Assert.Equal(0, cierres);
        Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task CreacionDeRolAnterior_NoBorraUnFormularioNuevoTrasReactivar()
    {
        var m = Substitute.For<IMediator>(); SeguridadFase4Datos.Preparar(m, SeguridadFase4Datos.Usuario(), SeguridadFase4Datos.Rol());
        var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<CrearRol>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var nav = new NavigationStore(); var vm = new RolesViewModel(m, SeguridadFase4Datos.Sesion(), nav); await vm.CargaActual;
        vm.NombreRol = "Consulta de caja"; vm.Permisos.First().Seleccionado = true;
        var crear = vm.CrearRolCommand.ExecuteAsync(null);
        vm.Desactivar(); vm.Activar(); vm.NombreRol = "Consulta de cartera";
        respuesta.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid())); await crear;
        Assert.Equal("Consulta de cartera", vm.NombreRol);
        Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task SinPermisos_NoConsultaUsuariosNiRolesNiEjecutaMutaciones()
    {
        var m = Substitute.For<IMediator>(); var sesion = ContabilidadFase8Datos.Sesion(Permisos.ReportesVer);
        using var nav = new NavigationStore();
        var usuarios = new UsuariosViewModel(m, sesion, nav);
        var roles = new RolesViewModel(m, sesion, nav);
        await usuarios.CargaActual; await roles.CargaActual;
        usuarios.AlternarFormularioCommand.Execute(null);
        await usuarios.RegistrarCommand.ExecuteAsync(null);
        await roles.CrearRolCommand.ExecuteAsync(null);
        Assert.DoesNotContain(m.ReceivedCalls(), call => call.GetArguments().FirstOrDefault()
            is ListarUsuarios or ListarRoles or RegistrarUsuario or CrearRol);
    }
}
