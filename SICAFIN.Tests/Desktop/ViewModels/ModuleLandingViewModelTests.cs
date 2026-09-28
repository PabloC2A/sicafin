using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Navigation;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ModuleLandingViewModelTests
{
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
}
