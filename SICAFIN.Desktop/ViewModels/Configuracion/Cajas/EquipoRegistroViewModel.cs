using SICAFIN.Desktop.ViewModels.Dialogs;
namespace SICAFIN.Desktop.ViewModels.Configuracion.Cajas;
public sealed class EquipoRegistroViewModel : DialogContenedorBase<ConfiguracionCajasViewModel>
{
    public EquipoRegistroViewModel(ConfiguracionCajasViewModel padre)
        : base(padre, "Registrar nuevo equipo", "Complete los campos obligatorios.", padre.CrearCajaCommand, padre.CerrarFormularioCommand) { }
}
