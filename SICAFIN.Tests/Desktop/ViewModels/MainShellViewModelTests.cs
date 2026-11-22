using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.ViewModels.Notificaciones;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class MainShellViewModelTests
{
    [Fact]
    public async Task Fase10_BuzonConsultaTodasLasAgenciasYNoPublicaUnaConsultaParcial()
    {
        var m = Substitute.For<IMediator>();
        var matriz = ContabilidadFase8Datos.Agencia(nombre: "Matriz"); var norte = ContabilidadFase8Datos.Agencia(nombre: "Norte");
        m.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Clientes.Dtos.SucursalDto>>.Exitoso([matriz, norte]));
        var a = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Matriz", new(2026, 10, 3), Guid.NewGuid());
        var b = a with { Id = Guid.NewGuid(), Mensaje = "Norte" };
        m.Send(new SICAFIN.Application.Notificaciones.ListarPendientes(matriz.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Exitoso([a]));
        m.Send(new SICAFIN.Application.Notificaciones.ListarPendientes(norte.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Exitoso([b]));
        using var nav = new NavigationStore(); using var shell = CrearShell(m, nav);
        await shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        Assert.Equal(2, shell.CantidadNoLeidas);
        Assert.Contains(shell.Notificaciones, n => n.Id == b.Id && n.SucursalId == norte.Id && n.SucursalNombre == "Norte");
        m.Send(new SICAFIN.Application.Notificaciones.ListarPendientes(norte.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Fallido(SICAFIN.Domain.Common.DomainError.BusinessRule("No disponible")));
        await shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        Assert.Contains("Norte", shell.ErrorNotificaciones); Assert.Equal(2, shell.CantidadNoLeidas);
    }

    private sealed class PantallaDePrueba : SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase { }

    private static SesionActual SesionCon(params string[] permisos)
    {
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(
            Guid.CreateVersion7(), "cajero1", "Carla Cajera", Guid.CreateVersion7(), "Cajero",
            permisos, DateTime.UtcNow));
        return sesion;
    }

    private static MainShellViewModel CrearShell(
        IMediator mediador,
        NavigationStore navigationStore,
        SesionActual? sesion = null,
        IViewModelFactory? factory = null)
    {
        sesion ??= SesionCon(Permisos.ClientesConsultar);
        // OJO: los VMs reales se construyen ANTES de configurar Returns:
        // sus ctores disparan cargas fire-and-forget que llaman al mediador,
        // y esa llamada "roba" el contexto de ultima-llamada de NSubstitute.
        var home = new InicioViewModel(mediador, navigationStore, FechaFija.Defecto, sesion);
        var socios = new SociosListViewModel(mediador, sesion, navigationStore);
        var f = factory ?? Substitute.For<IViewModelFactory>();
        f.Crear<InicioViewModel>().Returns(home);
        f.Crear<SociosListViewModel>().Returns(socios);
        var shell = new MainShellViewModel(navigationStore, mediador, sesion, f, FechaFija.Defecto);
        f.Crear<CentroNotificacionesViewModel>().Returns(_ => new CentroNotificacionesViewModel(shell, navigationStore));
        return shell;
    }

    [Fact]
    public async Task Desbloquear_ConPermisosActualizados_ActualizaMenuYVuelveAInicio()
    {
        var mediator = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var sesion = SesionCon(Permisos.ClientesConsultar);
        using var shell = CrearShell(mediator, store, sesion);
        shell.NavigateToCommand.Execute("Socios");
        Assert.IsType<SociosListViewModel>(shell.CurrentViewModel);
        var nueva = sesion.Sesion! with { RolId = Guid.NewGuid(), Rol = "Operador", Permisos = [Permisos.AhorrosOperar] };
        mediator.Send(Arg.Any<SICAFIN.Application.Seguridad.Comandos.AutenticarUsuario>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<SesionDto>.Exitoso(nueva));
        shell.SesionBloqueada = true;
        shell.ClaveDesbloqueo = "clave";

        await shell.DesbloquearSesionCommand.ExecuteAsync(null);

        Assert.False(shell.SesionBloqueada);
        Assert.Equal("Operador", shell.SidebarViewModel.UserRole);
        Assert.DoesNotContain(shell.SidebarViewModel.FlatItems.OfType<NavigationItem>(), i => i.RouteKey == "Socios");
        Assert.Contains(shell.SidebarViewModel.FlatItems.OfType<NavigationItem>(), i => i.RouteKey == "TurnoCaja");
        Assert.IsType<InicioViewModel>(shell.CurrentViewModel);
        Assert.False(sesion.Tiene(Permisos.ClientesConsultar));
    }

    [Fact]
    public async Task Desbloquear_SinCambios_RetiraLaPantallaAnteriorYVuelveAInicio()
    {
        var mediator = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var sesion = SesionCon(Permisos.ClientesConsultar);
        using var shell = CrearShell(mediator, store, sesion);
        shell.NavigateToCommand.Execute("Socios");
        var pantalla = shell.CurrentViewModel;
        mediator.Send(Arg.Any<SICAFIN.Application.Seguridad.Comandos.AutenticarUsuario>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<SesionDto>.Exitoso(sesion.Sesion!));
        shell.SesionBloqueada = true;
        Assert.Null(shell.CurrentViewModel);
        Assert.False(sesion.Autenticado);
        shell.ClaveDesbloqueo = "clave";

        await shell.DesbloquearSesionCommand.ExecuteAsync(null);

        Assert.False(shell.SesionBloqueada);
        Assert.True(sesion.Autenticado);
        Assert.IsType<InicioViewModel>(shell.CurrentViewModel);
        Assert.NotSame(pantalla, shell.CurrentViewModel);
    }

    [Fact]
    public void Ctor_ArrancaEnInicio()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        Assert.IsType<InicioViewModel>(shell.CurrentViewModel);
        Assert.Equal("SICAFIN", shell.ModuleName);
        Assert.NotEmpty(shell.SystemVersionDisplay);
    }

    [Fact]
    public void Ctor_MuestraLaFechaOperativaNoLaDelReloj()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        Assert.Equal("15 de Septiembre, 2026", Assert.IsType<InicioViewModel>(shell.CurrentViewModel).FechaActual);
    }

    [Fact]
    public void NavigateTo_RutaDesconocida_ConservaVistaYNotifica()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        var anterior = shell.CurrentViewModel;
        shell.NavigateToCommand.Execute("RutaInventada");
        Assert.Same(anterior, shell.CurrentViewModel);
        Assert.Equal("Navegación no disponible", navigationStore.TituloNotificacion);
    }

    [Fact]
    public void NavigateTo_RutaConocida_CambiaVistaYModulo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        shell.NavigateToCommand.Execute("Socios");

        Assert.IsType<SociosListViewModel>(shell.CurrentViewModel);
        Assert.Equal("Socios", shell.ModuloActual);
        Assert.True(shell.EsModuloSocios);
    }

    [Fact]
    public void ToggleSidebarCommand_AlternaColapso()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);
        bool inicial = shell.SidebarCollapsed;

        shell.ToggleSidebarCommand.Execute(null);

        Assert.NotEqual(inicial, shell.SidebarCollapsed);

        shell.ToggleSidebarCommand.Execute(null);

        Assert.Equal(inicial, shell.SidebarCollapsed);
    }

    [Fact]
    public void LogoutCommand_DisparaEvento()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);
        bool disparado = false;
        shell.LogoutRequested += () => disparado = true;

        shell.LogoutCommand.Execute(null);

        Assert.True(disparado);
    }

    [Fact]
    public void AbrirBusqueda_MuestraModalBusqueda()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        shell.AbrirBusquedaCommand.Execute(null);

        Assert.True(navigationStore.IsModalOpen);
        Assert.IsType<BusquedaGlobalViewModel>(navigationStore.CurrentModalViewModel);

        shell.CloseModalCommand.Execute(null);

        Assert.False(navigationStore.IsModalOpen);
    }

    [Fact]
    public void Dispose_EsIdempotenteYNoLanza()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var shell = CrearShell(mediador, navigationStore);

        shell.Dispose();
        var ex = Record.Exception(() => shell.Dispose());

        Assert.Null(ex);
    }

    [Fact]
    public void NavigateTo_RutaSinPermiso_NoNavegaYMuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore, SesionCon());
        var anterior = shell.CurrentViewModel;

        shell.NavigateToCommand.Execute("Socios");

        Assert.Same(anterior, shell.CurrentViewModel);
        Assert.True(navigationStore.HayNotificacionAbierta);
        Assert.False(navigationStore.EsNotificacionExitosa);
        Assert.Null(shell.ModuloActual);
    }

    [Fact]
    public void Sidebar_SoloMuestraRutasAutorizadas()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore,
            SesionCon(Permisos.ClientesConsultar, Permisos.AhorrosOperar));

        var rutas = shell.SidebarViewModel.FlatItems.OfType<NavigationItem>().Select(i => i.RouteKey).ToList();

        Assert.Contains("Inicio", rutas);
        Assert.Contains("Socios", rutas);
        Assert.Contains("TurnoCaja", rutas);
        Assert.DoesNotContain("UsuariosSistema", rutas);
        Assert.DoesNotContain("Personal", rutas);
        Assert.DoesNotContain("LibroDiario", rutas);
        Assert.DoesNotContain(shell.SidebarViewModel.AccesosRapidos, a => a.RouteKey == "SolicitudCredito");
    }

    [Fact]
    public void SinSesion_RolVacioYSinEntradasDeNavegacion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore, new SesionActual());

        var rutas = shell.SidebarViewModel.FlatItems.OfType<NavigationItem>().Select(i => i.RouteKey).ToList();

        Assert.Equal("Usuario", shell.SidebarViewModel.UserRole);
        Assert.Empty(rutas);
    }
    [Fact]
    public async Task MarcarTodas_FalloParcial_ConservaLosAvisosPendientes()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediador, store);
        var primero = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "TurnoSinCerrar", "Primero", new DateOnly(2026, 10, 4), null);
        var segundo = primero with { Id = Guid.NewGuid(), Mensaje = "Segundo" };
        shell.Notificaciones.Add(primero); shell.Notificaciones.Add(segundo); shell.CantidadNoLeidas = 2;
        mediador.Send(Arg.Is<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(c => c.NotificacionId == primero.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Exitoso(primero.Id));
        mediador.Send(Arg.Is<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(c => c.NotificacionId == segundo.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        await shell.MarcarTodasLeidasCommand.ExecuteAsync(null);
        Assert.Equal(segundo, Assert.Single(shell.Notificaciones));
        Assert.Equal(1, shell.CantidadNoLeidas);
    }

    [Fact]
    public async Task MarcarUna_Fallo_NoOcultaElAviso()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediador, store);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Aviso de prueba", new DateOnly(2026, 10, 4), null);
        shell.Notificaciones.Add(aviso); shell.CantidadNoLeidas = 1;
        mediador.Send(Arg.Any<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        await shell.MarcarUnaLeidaCommand.ExecuteAsync(aviso);
        Assert.Equal(aviso, Assert.Single(shell.Notificaciones));
        Assert.Equal(1, shell.CantidadNoLeidas);
    }
    [Fact]
    public async Task ActualizarAvisos_FalloConsulta_MuestraErrorYConservaLaLista()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediador, store);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Aviso ficticio", new DateOnly(2026, 10, 4), null);
        shell.Notificaciones.Add(aviso); shell.CantidadNoLeidas = 1;
        mediador.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Clientes.Dtos.SucursalDto>>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        await shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        Assert.False(shell.CargandoNotificaciones);
        Assert.NotEmpty(shell.ErrorNotificaciones);
        Assert.Equal(aviso, Assert.Single(shell.Notificaciones));
        Assert.Equal(1, shell.CantidadNoLeidas);
    }
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AbrirAviso_EsperaLaCargaYLeeSoloCuandoEsExitosa(bool cargaExitosa, bool cambiaPantalla)
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var sesion = SesionCon(SICAFIN.Domain.Seguridad.Permisos.CreditosConsultar);
        var factory = Substitute.For<IViewModelFactory>();
        var credito = NavegacionNotificacionesTests.Credito(Guid.NewGuid());
        var ficha = new SICAFIN.Desktop.ViewModels.Creditos.CreditoFichaViewModel(mediador, sesion,
            Substitute.For<SICAFIN.Application.Reporting.IServicioReportes>(), store, Substitute.For<IDialogService>());
        factory.Crear<SICAFIN.Desktop.ViewModels.Creditos.CreditoFichaViewModel>().Returns(ficha);
        using var shell = CrearShell(mediador, store, sesion, factory);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida",
            "Aviso de prueba", new DateOnly(2026, 10, 4), credito.Id);
        shell.Notificaciones.Add(aviso); shell.CantidadNoLeidas = 1; shell.NotificacionesAbiertas = true;
        var carga = new TaskCompletionSource<SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Creditos.Dtos.CreditoDto>>();
        mediador.Send(new SICAFIN.Application.Creditos.Consultas.ObtenerCredito(credito.Id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Creditos.Dtos.CreditoDto>.Exitoso(credito)), carga.Task);
        mediador.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ConsultarCliente>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Clientes.Dtos.ClienteDto>.Fallido(SICAFIN.Domain.Common.DomainError.Invalid("Sin datos secundarios de prueba")));
        mediador.Send(Arg.Any<SICAFIN.Application.Productos.Consultas.ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Productos.Dtos.ProductoCreditoDto>>.Exitoso([]));
        mediador.Send(Arg.Any<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Exitoso(aviso.Id));
        var apertura = shell.AbrirNotificacionCommand.ExecuteAsync(aviso);
        Assert.False(shell.NotificacionesAbiertas);
        Assert.True(shell.AbriendoNotificacion);
        Assert.Single(shell.Notificaciones);
        await mediador.DidNotReceive().Send(Arg.Any<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(), Arg.Any<CancellationToken>());
        if (cambiaPantalla) store.CurrentViewModel = new PantallaDePrueba();
        carga.SetResult(cargaExitosa
            ? SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Creditos.Dtos.CreditoDto>.Exitoso(credito)
            : SICAFIN.Domain.Common.Resultado<SICAFIN.Application.Creditos.Dtos.CreditoDto>.Fallido(SICAFIN.Domain.Common.DomainError.NotFound("Crédito", credito.Id)));
        await apertura;
        Assert.False(shell.AbriendoNotificacion);
        Assert.Equal(cargaExitosa && !cambiaPantalla ? 0 : 1, shell.CantidadNoLeidas);
        Assert.Equal(cargaExitosa && !cambiaPantalla ? 0 : 1, shell.Notificaciones.Count);
    }
    private static void PrepararBuzon(IMediator mediator)
    {
        mediator.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Clientes.Dtos.SucursalDto>>.Exitoso(
                [new(Guid.NewGuid(), "Matriz", "01", null, null, null, true, null, true)]));
    }

    [Fact]
    public async Task AvisosNuevos_NoAnunciaInicialesNiRepiteUnaActualizacion()
    {
        var mediator = Substitute.For<IMediator>();
        PrepararBuzon(mediator);
        var inicial = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Inicial", new DateOnly(2026, 10, 4), Guid.NewGuid());
        var nuevo = inicial with { Id = Guid.NewGuid(), Mensaje = "Nuevo" };
        mediator.Send(Arg.Any<SICAFIN.Application.Notificaciones.ListarPendientes>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Exitoso([inicial]));
        using var store = new NavigationStore();
        using var shell = CrearShell(mediator, store);
        store.LimpiarNotificacion();
        Assert.Equal(1, shell.CantidadNoLeidas);
        Assert.Empty(shell.AvisosNuevos);
        mediator.Send(Arg.Any<SICAFIN.Application.Notificaciones.ListarPendientes>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Exitoso([inicial, nuevo, nuevo]));
        await shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        Assert.Equal(2, shell.CantidadNoLeidas);
        var anunciado = Assert.Single(shell.AvisosNuevos);
        Assert.Equal(nuevo.Id, anunciado.Id);
        Assert.Equal("Matriz", anunciado.SucursalNombre);
        Assert.NotNull(anunciado.SucursalId);
        Assert.True(shell.MostrarAvisoNuevo);
        Assert.Equal("Consulta el detalle en el centro de notificaciones.", shell.MensajeAvisoNuevo);
        Assert.Equal(SICAFIN.Desktop.Navigation.Models.TipoNotificacion.Advertencia, shell.TipoAvisoNuevo);
        Assert.DoesNotContain(nuevo.Mensaje, shell.MensajeAvisoNuevo, StringComparison.Ordinal);
        shell.CerrarAvisoNuevoCommand.Execute(null);
        int cambios = 0;
        shell.Notificaciones.CollectionChanged += (_, _) => cambios++;
        await shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        Assert.Empty(shell.AvisosNuevos);
        Assert.Equal(0, cambios);
    }

    [Fact]
    public async Task AvisosNuevos_LecturaNoSeRevierteConRespuestaAntigua()
    {
        var mediator = Substitute.For<IMediator>();
        PrepararBuzon(mediator);
        using var store = new NavigationStore();
        using var shell = CrearShell(mediator, store);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Aviso", new DateOnly(2026, 10, 4), null);
        shell.Notificaciones.Add(aviso);
        var pendiente = new TaskCompletionSource<SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>>();
        mediator.Send(Arg.Any<SICAFIN.Application.Notificaciones.ListarPendientes>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        mediator.Send(Arg.Any<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Exitoso(aviso.Id));
        var actualizar = shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        await shell.MarcarUnaLeidaCommand.ExecuteAsync(aviso);
        pendiente.SetResult(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Exitoso([aviso]));
        await actualizar;
        Assert.Empty(shell.Notificaciones);
        Assert.Empty(shell.AvisosNuevos);
        Assert.Equal(0, shell.CantidadNoLeidas);
    }

    [Fact]
    public async Task AvisosNuevos_CierreDeSesionDescartaRespuestaTardia()
    {
        var mediator = Substitute.For<IMediator>();
        PrepararBuzon(mediator);
        using var store = new NavigationStore();
        using var shell = CrearShell(mediator, store);
        var pendiente = new TaskCompletionSource<SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>>();
        mediator.Send(Arg.Any<SICAFIN.Application.Notificaciones.ListarPendientes>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var actualizar = shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        shell.Dispose();
        pendiente.SetResult(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Notificaciones.NotificacionDto>>.Exitoso(
            [new(Guid.NewGuid(), "CuotaVencida", "Tardío", new DateOnly(2026, 10, 4), null)]));
        await actualizar;
        Assert.Empty(shell.Notificaciones);
        Assert.Empty(shell.AvisosNuevos);
    }

    [Fact]
    public void AvisosNuevos_VariosAbrenCentroYSinInterrumpirModal()
    {
        var mediator = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediator, store);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Uno", new DateOnly(2026, 10, 4), null);
        store.LimpiarNotificacion();
        shell.AvisosNuevos = [aviso with { Tipo = "ProvisionGenerada" }];
        Assert.Equal(TipoNotificacion.Informacion, shell.TipoAvisoNuevo);
        Assert.Equal("Nuevo aviso informativo", shell.TituloAvisoNuevo);
        shell.AvisosNuevos = [aviso, aviso with { Id = Guid.NewGuid() }];
        Assert.True(shell.MostrarAvisoNuevo);
        shell.AbrirBusquedaCommand.Execute(null);
        Assert.False(shell.MostrarAvisoNuevo);
        shell.CloseModalCommand.Execute(null);
        Assert.True(shell.MostrarAvisoNuevo);
        shell.VerAvisoNuevoCommand.Execute(null);
        Assert.IsType<SICAFIN.Desktop.ViewModels.Notificaciones.CentroNotificacionesViewModel>(shell.CurrentViewModel);
        Assert.False(shell.NotificacionesAbiertas);
        Assert.Empty(shell.AvisosNuevos);
    }
}
