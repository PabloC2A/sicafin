using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class IntegracionFase10Tests
{
    [Fact]
    public async Task InicioDescartaTurnoDeConsultaAnteriorYNoBloqueaLaConsultaNueva()
    {
        var m = InicioFinancieroViewModelTests.Mediador(); using var nav = new NavigationStore();
        var pendiente = new TaskCompletionSource<Resultado<SICAFIN.Application.Caja.Dtos.TurnoCajaDto?>>(); var consultas = 0;
        m.Send(Arg.Any<SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(_ => ++consultas == 1 ? pendiente.Task : Task.FromResult(Resultado<SICAFIN.Application.Caja.Dtos.TurnoCajaDto?>.Exitoso(null)));
        m.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([]));
        m.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<SICAFIN.Application.Clientes.Dtos.ListaPaginada<SICAFIN.Application.Clientes.Dtos.ClienteDto>>.Exitoso(new([], 0, 1, 100, 0)));
        m.Send(Arg.Any<SICAFIN.Application.Caja.Consultas.ListarMovimientosCaja>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SICAFIN.Application.Caja.Dtos.MovimientoCajaDto>>.Exitoso([]));
        var vm = new SICAFIN.Desktop.ViewModels.Inicio.InicioViewModel(m, nav, FechaFija.Defecto, InicioFinancieroViewModelTests.SesionCompleta());
        await vm.RecargarCommand.ExecuteAsync(null); Assert.False(vm.Ocupado);
        pendiente.SetResult(Resultado<SICAFIN.Application.Caja.Dtos.TurnoCajaDto?>.Exitoso(new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "anterior", 100, 100, "Abierto", null, null, null, null, [])));
        await vm.CargaActual; Assert.Null(vm.TurnoActivo); Assert.False(vm.HayErrorConsulta);
    }

    [Fact]
    public async Task PersonalYClaveNoMutanSinSesionAutorizada()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var sesion = new SesionActual();
        var personal = new SICAFIN.Desktop.ViewModels.Personal.PersonalViewModel(m, sesion, nav, Substitute.For<IDialogService>()); await personal.CargaActual;
        personal.AbrirNuevoCommand.Execute(null); await personal.ConfirmarCommand.ExecuteAsync(null); personal.DesactivarCommand.Execute(Guid.NewGuid());
        var clave = new ClaveViewModel(m, sesion, nav) { ClaveActual = "Anterior-2026", ClaveNueva = "Actualizada-2026", Confirmacion = "Actualizada-2026" };
        await clave.CambiarClaveCommand.ExecuteAsync(null);
        Assert.Null(nav.CurrentModalViewModel);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CambiarClave or SICAFIN.Application.Personal.Comandos.CrearPersonal or SICAFIN.Application.Personal.Comandos.DesactivarPersonal);
    }

    [Fact]
    public async Task Anuales_PaginacionFiltrosSinSumarMonedas_ErrorNoSePresentaComoVacio()
    {
        var m = Substitute.For<IMediator>();
        var filas = Enumerable.Range(1, 10).Select(i => new ResumenAnualDto(Guid.NewGuid(), 2025, $"1.{i:00}", "01", i == 10 ? "EUR" : "USD", 100m, 20m, 80m)).ToArray();
        m.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso(filas));
        using var nav = new NavigationStore(); var vm = new ResumenesAnualesViewModel(m, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto); await vm.CargaActual;
        Assert.True(vm.MostrarResultados); Assert.Equal(10, vm.Paginador.TotalItems); Assert.Equal(8, vm.Paginador.Elementos.Count);
        vm.Paginador.NextPageCommand.Execute(null); await vm.ConsultarCommand.ExecuteAsync(null); Assert.Equal(2, vm.Paginador.CurrentPage);
        vm.Busqueda = "eur"; Assert.Equal("EUR", Assert.Single(vm.Paginador.Elementos).MonedaCodigo);
        vm.Busqueda = "inexistente"; Assert.True(vm.MostrarVacio);
        m.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ResumenAnualDto>>.Fallido(DomainError.BusinessRule("Sin acceso a los registros")));
        await vm.ConsultarCommand.ExecuteAsync(null); Assert.True(vm.HayError); Assert.False(vm.MostrarVacio); Assert.False(vm.MostrarResultados);
    }

    [Fact]
    public async Task Anuales_NoConsultaSinPermisoYDescartaOtroAnioOSalida()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var denegado = new ResumenesAnualesViewModel(m, ContabilidadFase8Datos.Sesion(Permisos.ClientesConsultar), nav, FechaFija.Defecto); await denegado.CargaActual;
        Assert.True(denegado.HayError); Assert.Empty(m.ReceivedCalls());
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<ResumenAnualDto>>>();
        m.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new ResumenesAnualesViewModel(m, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto); vm.Anio = 2025;
        pendiente.SetResult(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso([new(Guid.NewGuid(), 2026, "1", "01", "USD", 10, 0, 10)])); await vm.CargaActual;
        Assert.False(vm.MostrarResultados); Assert.False(vm.HayConsulta);
        vm.Anio = 1999; await vm.ConsultarCommand.ExecuteAsync(null); Assert.True(vm.HayError);
        var fuera = new TaskCompletionSource<Resultado<IReadOnlyList<ResumenAnualDto>>>();
        m.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(fuera.Task);
        vm.Anio = 2025; var consulta = vm.ConsultarCommand.ExecuteAsync(null); vm.Desactivar();
        fuera.SetResult(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso([])); await consulta; Assert.False(vm.HayConsulta);
    }

    [Fact]
    public async Task SeguridadSinPermisoNoMutaYConfirmacionNoSobreviveAlCambioDeSesion()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var sesion = ContabilidadFase8Datos.Sesion(Permisos.ClientesConsultar);
        var usuario = new UsuarioDto(Guid.NewGuid(), "operador", "Operador", Guid.NewGuid(), "Caja", true, false, null, DateTime.UtcNow)
        { PuedeAdministrar = true };
        m.Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<UsuarioDto>>.Exitoso([usuario]));
        m.Send(Arg.Any<ListarRolesAsignables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RolAsignableDto>>.Exitoso([]));
        var vm = new UsuariosViewModel(m, sesion, nav); await vm.CargaActual; vm.UsuarioSeleccionado = usuario;
        vm.AlternarFormularioCommand.Execute(null); await vm.BloquearCommand.ExecuteAsync(null); await vm.DesactivarCommand.ExecuteAsync(null); await vm.RegistrarCommand.ExecuteAsync(null);
        Assert.False(vm.PuedeGestionarRoles); Assert.Null(nav.CurrentModalViewModel);
        sesion.Iniciar(ContabilidadFase8Datos.Sesion(Permisos.AdminUsuarios).Sesion!); await vm.BloquearCommand.ExecuteAsync(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel); sesion.Cerrar(); dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is BloquearUsuario or DesactivarUsuario or RegistrarUsuario);
        var roles = new RolesViewModel(m, sesion, nav); await roles.CargaActual; roles.AlternarFormularioCommand.Execute(null); await roles.CrearRolCommand.ExecuteAsync(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CrearRol);
    }

    [Fact]
    public async Task BloqueoConfirmaUnaVezYRecargaLaSeleccionConSuEstadoReal()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var usuario = new UsuarioDto(Guid.NewGuid(), "operador", "Operador", Guid.NewGuid(), "Caja", true, false, null, DateTime.UtcNow)
        { PuedeAdministrar = true };
        m.Send(Arg.Any<ListarUsuarios>(), Arg.Any<CancellationToken>()).Returns(_ => Resultado<IReadOnlyList<UsuarioDto>>.Exitoso([usuario]));
        m.Send(Arg.Any<ListarRolesAsignables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RolAsignableDto>>.Exitoso([]));
        m.Send(Arg.Any<BloquearUsuario>(), Arg.Any<CancellationToken>()).Returns(_ => { usuario = usuario with { Bloqueado = true }; return Resultado<Guid>.Exitoso(usuario.Id); });
        var vm = new UsuariosViewModel(m, ContabilidadFase8Datos.Sesion(Permisos.AdminUsuarios), nav); await vm.CargaActual; vm.UsuarioSeleccionado = usuario;
        await vm.BloquearCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.Ocupado); dialogo.ConfirmCommand.Execute(null);
        Assert.True(vm.UsuarioSeleccionado!.Bloqueado); Assert.False(vm.PuedeBloquearSeleccionado); Assert.True(vm.PuedeDesbloquearSeleccionado);
        await m.Received(1).Send(Arg.Any<BloquearUsuario>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AvisoCreditoCompruebaAgenciaAntesDeNavegar(bool misma)
    {
        var m = Substitute.For<IMediator>(); var id = Guid.NewGuid(); var agencia = Guid.NewGuid();
        m.Send(new ObtenerCredito(id), Arg.Any<CancellationToken>()).Returns(Resultado<SICAFIN.Application.Creditos.Dtos.CreditoDto>.Exitoso(
            NavegacionNotificacionesTests.Credito(id) with { SucursalId = misma ? agencia : Guid.NewGuid() }));
        var resultado = await new ResolvedorDestinoNotificacion(m, _ => true).ResolverAsync(new(Guid.NewGuid(), "CuotaVencida", "Aviso", new(2026, 10, 3), id, agencia), default);
        Assert.Equal(misma, resultado.EsExitoso);
        if (!misma) Assert.Contains("agencia", resultado.Errores[0].Mensaje);
    }
}
