using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Navigation;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ModuleLandingViewModelTests
{
    private static readonly string[] ProductRoutes = ["ProductosCredito", "ProductosAhorro", "ProductosAporte", "CatalogosCargos"];
    private static readonly string[] AdminRoutes = ["UsuariosSistema", "Organizacion", "Sistema", "Productos"];
    [Fact]
    public void SociosLanding_ExponeTituloYGruposDeAcceso()
    {
        using var navigationStore = new NavigationStore();
        var vm = new SociosLandingViewModel(navigationStore);

        Assert.Equal("Socios", vm.Titulo);
        Assert.NotEmpty(vm.Grupos);
        Assert.All(vm.Grupos, g => Assert.NotEmpty(g.Links));
    }

    [Fact]
    public void Navegar_SolicitaNavegacionConLaRutaDelEnlace()
    {
        using var navigationStore = new NavigationStore();
        var vm = new SociosLandingViewModel(navigationStore);
        (string Ruta, object? Parametro)? navegacion = null;
        navigationStore.NavegacionSolicitada += (ruta, parametro) => navegacion = (ruta, parametro);

        vm.NavegarCommand.Execute("Socios");

        Assert.NotNull(navegacion);
        Assert.Equal("Socios", navegacion.Value.Ruta);
    }
    [Fact]
    public void Productos_OfreceListadosSeparados_SegunPermiso()
    {
        using var store = new NavigationStore();
        var session = new SICAFIN.Desktop.Services.SesionActual();
        Assert.Empty(new ProductosLandingViewModel(store, session).Enlaces);
        session.Iniciar(new SICAFIN.Application.Seguridad.Dtos.SesionDto(Guid.NewGuid(), "admin", "Admin", Guid.NewGuid(), "Administrador", [SICAFIN.Domain.Seguridad.Permisos.CatalogosGestionar], DateTime.UtcNow));
        var menu = new ProductosLandingViewModel(store, session);
        Assert.Equal(ProductRoutes, menu.Enlaces.Select(l => l.RouteKey));
        Assert.DoesNotContain(menu.Enlaces, l => l.RouteKey == "Productos");
    }

    [Fact]
    public void Administracion_OrganizaLasCuatroEntradas_ConRegreso()
    {
        using var store = new NavigationStore();
        var menu = new AdminLandingViewModel(store);
        Assert.Equal(AdminRoutes, menu.Enlaces.Select(l => l.RouteKey));
        string? destination = null;
        store.NavegacionSolicitada += (route, _) => destination = route;
        menu.NavegarRutaCommand.Execute("Inicio");
        Assert.Equal("Dashboard", destination);
        menu.NavegarRutaCommand.Execute("Administración");
        Assert.Equal("Administracion", destination);
    }
}
