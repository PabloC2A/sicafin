using System.Linq;
using Material.Icons;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
namespace SICAFIN.Desktop.ViewModels.Navigation;
public sealed class SistemaLandingViewModel : ModuleLandingViewModel
{
    public SistemaLandingViewModel(NavigationStore store, SesionActual session) : base(store)
    {
        Titulo = "Sistema"; Subtitulo = "Seleccione una opción para abrir su listado";
        LandingLink[] links = [new("Roles y permisos", "", MaterialIconKind.Security, "RolesPermisos"),new("Configuración general", "", MaterialIconKind.TuneVariant, "ConfiguracionGeneral"),new("Formas de pago", "", MaterialIconKind.CreditCardMultipleOutline, "CatalogosMediosPago"),new("Calendario y feriados", "", MaterialIconKind.CalendarMonthOutline, "CatalogosCalendario"),new("Riesgo y atrasos", "", MaterialIconKind.ShieldAlertOutline, "CatalogosRiesgo"),new("Procesos automáticos", "", MaterialIconKind.CogOutline, "CatalogosProcesos"),new("Catálogos financieros", "", MaterialIconKind.BankOutline, "CatalogosFinancieros"),new("Servicios externos", "", MaterialIconKind.CloudOutline, "ServiciosExternos")];
        AgregarGrupo("Opciones", links.Where(l => PermisosPorRuta.PuedeNavegar(l.RouteKey, session.Tiene)).ToArray());
    }
}
