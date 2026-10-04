using MediatR;
using NSubstitute;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Home;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class MainShellViewModelTests
{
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
        var home = new HomeViewModel(mediador, navigationStore, FechaFija.Defecto);
        var socios = new SociosListViewModel(mediador, sesion, navigationStore);
        var f = factory ?? Substitute.For<IViewModelFactory>();
        f.Crear<HomeViewModel>().Returns(home);
        f.Crear<SociosListViewModel>().Returns(socios);
        return new MainShellViewModel(navigationStore, mediador, sesion, f, FechaFija.Defecto);
    }

    [Fact]
    public void Ctor_ArrancaEnDashboard()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        Assert.IsType<HomeViewModel>(shell.CurrentViewModel);
        Assert.Equal("SICAFIN", shell.ModuleName);
        Assert.NotEmpty(shell.SystemVersionDisplay);
    }

    [Fact]
    public void Ctor_MuestraLaFechaOperativaNoLaDelReloj()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        Assert.Equal("15 de Septiembre, 2026", Assert.IsType<HomeViewModel>(shell.CurrentViewModel).FechaActual);
    }

    [Fact]
    public void NavigateTo_RutaDesconocida_MuestraPlaceholder()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore);

        shell.NavigateToCommand.Execute("RutaInventada");

        var placeholder = Assert.IsType<SimpleModuleDashboardViewModel>(shell.CurrentViewModel);
        Assert.Equal("RutaInventada", placeholder.Title);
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
        Assert.IsType<GlobalSearchViewModel>(navigationStore.CurrentModalViewModel);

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
        Assert.True(navigationStore.IsNotificationOpen);
        Assert.False(navigationStore.IsSuccessNotification);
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

        Assert.Contains("Dashboard", rutas);
        Assert.Contains("Socios", rutas);
        Assert.Contains("TurnoCaja", rutas);
        Assert.DoesNotContain("UsuariosSistema", rutas);
        Assert.DoesNotContain("Personal", rutas);
        Assert.DoesNotContain("LibroDiario", rutas);
        Assert.DoesNotContain(shell.SidebarViewModel.AccesosRapidos, a => a.RouteKey == "SolicitudCredito");
    }

    [Fact]
    public void SinSesion_RolVacioYSoloRutasSinPermiso()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        using var shell = CrearShell(mediador, navigationStore, new SesionActual());

        var rutas = shell.SidebarViewModel.FlatItems.OfType<NavigationItem>().Select(i => i.RouteKey).ToList();

        Assert.Equal("Usuario", shell.SidebarViewModel.UserRole);
        Assert.Equal(["Dashboard"], rutas);
    }
    [Fact]
    public async Task MarcarTodas_FalloParcial_ConservaLosAvisosPendientes()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediador, store);
        var primero = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "TurnoSinCerrar", "Primero", new DateOnly(2026, 10, 4), null);
        var segundo = primero with { Id = Guid.NewGuid(), Mensaje = "Segundo" };
        shell.Notificaciones.Add(primero); shell.Notificaciones.Add(segundo); shell.UnreadCount = 2;
        mediador.Send(Arg.Is<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(c => c.NotificacionId == primero.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Exitoso(primero.Id));
        mediador.Send(Arg.Is<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(c => c.NotificacionId == segundo.Id), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        await shell.MarkAllReadCommand.ExecuteAsync(null);
        Assert.Equal(segundo, Assert.Single(shell.Notificaciones));
        Assert.Equal(1, shell.UnreadCount);
    }

    [Fact]
    public async Task MarcarUna_Fallo_NoOcultaElAviso()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediador, store);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Aviso de prueba", new DateOnly(2026, 10, 4), null);
        shell.Notificaciones.Add(aviso); shell.UnreadCount = 1;
        mediador.Send(Arg.Any<SICAFIN.Application.Notificaciones.MarcarNotificacionLeida>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<Guid>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        await shell.MarkOneReadCommand.ExecuteAsync(aviso);
        Assert.Equal(aviso, Assert.Single(shell.Notificaciones));
        Assert.Equal(1, shell.UnreadCount);
    }
    [Fact]
    public async Task ActualizarAvisos_FalloConsulta_MuestraErrorYConservaLaLista()
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        using var shell = CrearShell(mediador, store);
        var aviso = new SICAFIN.Application.Notificaciones.NotificacionDto(Guid.NewGuid(), "CuotaVencida", "Aviso ficticio", new DateOnly(2026, 10, 4), null);
        shell.Notificaciones.Add(aviso); shell.UnreadCount = 1;
        mediador.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ListarSucursales>(), Arg.Any<CancellationToken>())
            .Returns(SICAFIN.Domain.Common.Resultado<IReadOnlyList<SICAFIN.Application.Clientes.Dtos.SucursalDto>>.Fallido(new SICAFIN.Domain.Common.DomainError("prueba", "No disponible")));
        await shell.ActualizarNotificacionesCommand.ExecuteAsync(null);
        Assert.False(shell.CargandoNotificaciones);
        Assert.NotEmpty(shell.ErrorNotificaciones);
        Assert.Equal(aviso, Assert.Single(shell.Notificaciones));
        Assert.Equal(1, shell.UnreadCount);
    }
}
