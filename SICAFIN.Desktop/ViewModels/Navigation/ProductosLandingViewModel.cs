using System.Linq;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
namespace SICAFIN.Desktop.ViewModels.Navigation;
public sealed class ProductosLandingViewModel : ModuleLandingViewModel
{
    public ProductosLandingViewModel(NavigationStore store, SesionActual session) : base(store)
    {
        Titulo = "Productos"; Subtitulo = "Seleccione una opción para abrir su listado";
        LandingLink[] links = [new("Productos de crédito", "", MaterialIconKind.CreditCardOutline, "ProductosCredito"),new("Productos de ahorro", "", MaterialIconKind.PiggyBankOutline, "ProductosAhorro"),new("Productos de aporte", "", MaterialIconKind.CertificateOutline, "ProductosAporte"),new("Cargos", "", MaterialIconKind.TagOutline, "CatalogosCargos")];
        AgregarGrupo("Opciones", links.Where(l => PermisosPorRuta.PuedeNavegar(l.RouteKey, session.Tiene)).ToArray());
    }
}
