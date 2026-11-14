using Material.Icons;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
namespace SICAFIN.Desktop.ViewModels.Navigation;
public sealed class SistemaLandingViewModel : ModuleLandingViewModel
{
    public SistemaLandingViewModel(NavigationStore store, SesionActual session) : base(store, session)
    {
        Titulo = "Sistema"; Subtitulo = "Seleccione una opción para abrir su listado";
        LandingLink[] links = [new("Respaldos y recuperación", "Copias verificadas de la base en uso", MaterialIconKind.DatabaseExportOutline, "Respaldos"),new("Roles y permisos", "", MaterialIconKind.Security, "RolesPermisos"),new("Configuración general", "", MaterialIconKind.TuneVariant, "ConfiguracionGeneral"),new("Formas de pago", "", MaterialIconKind.CreditCardMultipleOutline, "CatalogosMediosPago"),new("Calendario y feriados", "", MaterialIconKind.CalendarMonthOutline, "CatalogosCalendario"),new("Riesgo y atrasos", "", MaterialIconKind.ShieldAlertOutline, "CatalogosRiesgo"),new("Procesos registrados", "", MaterialIconKind.CogOutline, "CatalogosProcesos"),new("Catálogos financieros", "", MaterialIconKind.BankOutline, "CatalogosFinancieros"),new("Servicios externos", "", MaterialIconKind.CloudOutline, "ServiciosExternos")];
        AgregarGrupo("Opciones", links);
    }
}
