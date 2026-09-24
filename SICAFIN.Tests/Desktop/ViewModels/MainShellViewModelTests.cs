using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Home;
using SICAFIN.Desktop.ViewModels.Navigation;
using SICAFIN.Desktop.ViewModels.Socios;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class MainShellViewModelTests
{
    private static MainShellViewModel CrearShell(
        IMediator mediador,
        NavigationStore navigationStore,
        SesionActual? sesion = null,
        IViewModelFactory? factory = null)
    {
        sesion ??= new SesionActual();
        // OJO: los VMs reales se construyen ANTES de configurar Returns:
        // sus ctores disparan cargas fire-and-forget que llaman al mediador,
        // y esa llamada "roba" el contexto de ultima-llamada de NSubstitute.
        var home = new HomeViewModel(mediador, navigationStore);
        var socios = new SociosListViewModel(mediador, sesion, navigationStore);
        var f = factory ?? Substitute.For<IViewModelFactory>();
        f.Crear<HomeViewModel>().Returns(home);
        f.Crear<SociosListViewModel>().Returns(socios);
        return new MainShellViewModel(navigationStore, mediador, sesion, f);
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
}
