using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Validation;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class SeguridadFase4Datos
{
    public static SesionActual Sesion() => ContabilidadFase8Datos.Sesion(Permisos.AdminUsuarios, Permisos.AdminRoles);
    public static RolAsignableDto Rol() => new(Guid.NewGuid(), "Contador");
    public static UsuarioDto Usuario(Guid? id = null) => new(id ?? Guid.NewGuid(), "lucia.santillan", "Lucía Santillán",
        Guid.NewGuid(), "Oficial de crédito", true, false, null, new(2026, 11, 14)) { PuedeAdministrar = true };
    public static void Preparar(IMediator m, UsuarioDto usuario, RolAsignableDto rol)
    {
        m.Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<UsuarioDto>>.Exitoso([usuario]));
        m.Send(Arg.Any<ListarRolesAsignables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RolAsignableDto>>.Exitoso([rol]));
        m.Send(Arg.Any<ListarRoles>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RolDto>>.Exitoso(
            [new(rol.Id, rol.Nombre, "Consulta de registros contables", [Permisos.ContabilidadConsultar], true)]));
    }
}

public sealed class SeguridadCalidadFase4Tests
{
    private sealed class DialogoPrueba : ObservableViewModel;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginTardio_NoAbreSesionTrasSalirONuevoAcceso(bool otraSesion)
    {
        var m = Substitute.For<IMediator>();
        var respuesta = new TaskCompletionSource<Resultado<SesionDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<AutenticarUsuario>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        var sesion = new SesionActual();
        var vm = new LoginViewModel(m, sesion) { CodigoCajero = "lucia.santillan", Password = "ClaveFicticia1!" };
        var navegaciones = 0; vm.LoginSucceeded += _ => navegaciones++;
        var acceso = vm.LoginCommand.ExecuteAsync(null);
        var datos = SeguridadFase4Datos.Sesion().Sesion!;
        if (otraSesion) sesion.Iniciar(datos);
        else { vm.Desactivar(); vm.Activar(); vm.Password = "EntradaNueva2!"; }
        respuesta.SetResult(Resultado<SesionDto>.Exitoso(datos with { Codigo = "acceso-anterior" }));
        await acceso;
        Assert.Equal(0, navegaciones);
        if (otraSesion) { Assert.Same(datos, sesion.Sesion); Assert.Empty(vm.Password); }
        else { Assert.Null(sesion.Sesion); Assert.Equal("EntradaNueva2!", vm.Password); }
    }

    [Fact]
    public void SalirDeCambioDeClave_RetiraLosTresCamposYReveladoAlCerrarSesion()
    {
        using var nav = new NavigationStore();
        var sesion = SeguridadFase4Datos.Sesion();
        var vm = new ClaveViewModel(Substitute.For<IMediator>(), sesion, nav)
            { ClaveActual = "ActualFicticia1!", ClaveNueva = "NuevaFicticia2!", Confirmacion = "NuevaFicticia2!" };
        nav.CurrentViewModel = vm;
        sesion.Cerrar();
        Assert.Empty(vm.ClaveActual); Assert.Empty(vm.ClaveNueva); Assert.Empty(vm.Confirmacion);
        vm.ClaveActual = "OtraEntrada";
        nav.CurrentViewModel = null;
        Assert.Empty(vm.ClaveActual);
    }

    [Fact]
    public async Task CambioDeClaveTardio_NoLimpiaUnaNuevaEdicionNiPublicaExito()
    {
        var m = Substitute.For<IMediator>();
        var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<CambiarClave>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var nav = new NavigationStore();
        var vm = new ClaveViewModel(m, SeguridadFase4Datos.Sesion(), nav)
            { ClaveActual = "ActualFicticia1!", ClaveNueva = "NuevaFicticia2!", Confirmacion = "NuevaFicticia2!" };
        var cambio = vm.CambiarClaveCommand.ExecuteAsync(null);
        vm.Desactivar(); vm.Activar(); vm.ClaveActual = "NuevaEntrada3!";
        respuesta.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid())); await cambio;
        Assert.Equal("NuevaEntrada3!", vm.ClaveActual);
        Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ConfirmacionesDeUsuario_NoSobrevivenAlReingresoDeLaMismaSesion(int accion)
    {
        var m = Substitute.For<IMediator>();
        var usuario = SeguridadFase4Datos.Usuario(); var rol = SeguridadFase4Datos.Rol(); SeguridadFase4Datos.Preparar(m, usuario, rol);
        using var nav = new NavigationStore(); var sesion = SeguridadFase4Datos.Sesion();
        var vm = new UsuariosViewModel(m, sesion, nav); await vm.CargaActual;
        vm.UsuarioSeleccionado = usuario; vm.RolId = rol.Id;
        if (accion == 0) await vm.BloquearCommand.ExecuteAsync(null);
        else if (accion == 1) await vm.DesactivarCommand.ExecuteAsync(null);
        else await vm.AsignarRolCommand.ExecuteAsync(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        sesion.Iniciar(sesion.Sesion! with { });
        dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), call => call.GetArguments().FirstOrDefault() is BloquearUsuario or DesactivarUsuario or AsignarRol);
    }

    [Fact]
    public async Task CierreExternoDelRegistro_LimpiaClaveYNoCierraElDialogoSiguiente()
    {
        var m = Substitute.For<IMediator>(); var rol = SeguridadFase4Datos.Rol(); SeguridadFase4Datos.Preparar(m, SeguridadFase4Datos.Usuario(), rol);
        var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<RegistrarUsuario>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var nav = new NavigationStore(); var vm = new UsuariosViewModel(m, SeguridadFase4Datos.Sesion(), nav); await vm.CargaActual;
        vm.AlternarFormularioCommand.Execute(null);
        vm.Codigo = "valeria.rios"; vm.Nombres = "Valeria Ríos"; vm.Clave = "FicticiaSoloUi1!"; vm.RolId = rol.Id;
        var registrar = vm.RegistrarCommand.ExecuteAsync(null);
        nav.CloseModal(); Assert.Empty(vm.Clave);
        var siguiente = new DialogoPrueba(); nav.ShowModal(siguiente);
        respuesta.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid())); await registrar;
        Assert.Same(siguiente, nav.CurrentModalViewModel);
        Assert.False(nav.HayNotificacionAbierta);
        await m.Received(1).Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AltaConRolFueraDelCatalogo_NoEnviaElRegistro()
    {
        var m = Substitute.For<IMediator>(); SeguridadFase4Datos.Preparar(m, SeguridadFase4Datos.Usuario(), SeguridadFase4Datos.Rol());
        using var nav = new NavigationStore(); var vm = new UsuariosViewModel(m, SeguridadFase4Datos.Sesion(), nav); await vm.CargaActual;
        vm.Codigo = "valeria.rios"; vm.Nombres = "Valeria Ríos"; vm.Clave = "FicticiaSoloUi1!"; vm.RolId = Guid.NewGuid();
        await vm.RegistrarCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.GetErrors(nameof(vm.RolId)));
        Assert.DoesNotContain(m.ReceivedCalls(), call => call.GetArguments().FirstOrDefault() is RegistrarUsuario);
    }

    [Fact]
    public void Observador_DejaDeEscucharFueraYRevisaCambiosAlVolverSinSuscripcionesDuplicadas()
    {
        var sesion = SeguridadFase4Datos.Sesion(); var avisos = 0;
        var observador = new ObservadorSesion(sesion, () => avisos++);
        observador.Iniciar(); observador.Iniciar();
        sesion.Iniciar(sesion.Sesion! with { }); Assert.Equal(1, avisos);
        observador.Detener(); sesion.Cerrar(); Assert.Equal(1, avisos);
        observador.Iniciar(); Assert.Equal(2, avisos);
        observador.Detener();
    }
}
